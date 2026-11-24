using UnityEngine;
using System.Collections.Generic;

namespace ProjectLSD
{
    public sealed class CreatureController : MonoBehaviour
    {
        public SessionController session;
        public PlayerController player;
        public SensoryField senses;
        public Transform[] patrol;
        public Renderer[] scentTrail;
        [Header("Tuning")]
        public float patrolSpeed = 1.05f;
        public float investigateSpeed = 1.65f;
        public float chaseSpeed = 2.55f;
        [Min(.1f), Tooltip("Seconds without movement before patrol chooses another reachable destination.")]
        public float patrolStuckSeconds = 2f;
        Vector2 patrolProgressAnchor, recoveryDestination;
        float lastPatrolProgress;
        bool watchingPatrol, recoveringPatrol;
        [Header("Chase voice")]
        [UnityEngine.Serialization.FormerlySerializedAs("footstepHearingRadius")]
        [Min(0)] public float chaseHearingRadius = 8f;
        [Min(.1f)] public float chaseVoiceInterval = 1.6f;
        [Min(.01f)] public float chaseRevealRadius = 1.8f;
        float nextChaseVoice;
        bool wasChasing;
        [Header("Smell detection")]
        [Min(0), Tooltip("Player detection radius in world units. Smell passes through walls; zero disables it.")]
        public float smellRadius = 4f;
        public float smellLifetime = 13;
        [Min(0), Tooltip("Search duration after reaching the last detected player scent mark.")]
        public float trailSearchSeconds = 3f;
        public float touchDistance = .62f;
        public LayerMask walls = 256;
        [Header("Navigation bounds — match the authored floor")]
        public Vector2 gridMin = new Vector2(-12, -7);
        public int width = 25, height = 15;
        bool[] walkable;
        int[] previous, queue;
        readonly List<Vector2> path = new List<Vector2>();
        MaterialPropertyBlock block;
        float[] scentBorn;
        int scentIndex, patrolIndex, pathIndex;
        Vector2 target;
        Vector2 pathDestination;
        bool pathFound;
        int obstacles;
        [Min(.1f)] public float blockedScreamDelay = 2f;
        [Min(0)] public float screamHearingRadius = 6f;
        Vector2 progressAnchor, screamPosition;
        bool watchingProgress, screamed;
        float lastProgressTime;

        float alertUntil, chaseUntil, nextPath, nextScent;
        int lastPlayerScent;
        [Min(.1f)] public float vialSmellRadius = 3f;
        [Min(.1f)] public float vialHoldSeconds = 3f;
        [Min(.1f), Tooltip("Maximum time spent approaching a detected vial before its scent fades.")]
        public float vialApproachSeconds = 5f;
        float vialApproachDeadline;
        bool distractedByVial;
        float vialReleaseTime = -1;
        bool followingTrail;
        Vector2 lastTrailPosition;
        float trailSearchUntil = -1, nextTrailLook;
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(.35f, 1f, .6f, .65f);
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(0, smellRadius));
        }
        void Start()
        {
            block = new MaterialPropertyBlock(); scentBorn = new float[scentTrail.Length];
            for (int i = 0; i < scentTrail.Length; i++) { scentBorn[i] = -100; scentTrail[i].enabled = false; }
            walkable = new bool[width * height]; previous = new int[walkable.Length]; queue = new int[walkable.Length];
            obstacles = walls.value | FloorHole.Mask;
            for (int i = 0; i < walkable.Length; i++)
                walkable[i] = !Physics2D.OverlapCircle(Position(i), .39f, obstacles);
            target = patrol[0].position;
        }
        public void Hear(Vector2 source, float range)
        {
            if (!session.Playing || distractedByVial || Time.time < chaseUntil || followingTrail || Vector2.Distance(source, transform.position) > range) return;
            // Sound through walls is attenuated, not silenced.
            if (Physics2D.Linecast(source, transform.position, walls) && Vector2.Distance(source, transform.position) > range * .65f) return;
            target = source; alertUntil = Time.time + 5; nextPath = 0;
        }
        void FixedUpdate()
        {
            if (!session.Playing) return;
            Vector2 here = transform.position;
            Vector2 toPlayer = (Vector2)player.transform.position - here;
            float distance = toPlayer.magnitude;
            bool clear = !Physics2D.Linecast(here, player.transform.position, walls);
            bool inBeam = player.LightOn && distance < player.lightRange &&
                Vector2.Dot(player.Aim, -toPlayer.normalized) > Mathf.Cos(player.lightHalfAngle * Mathf.Deg2Rad);
            bool smellsPlayer = smellRadius > 0 && distance <= smellRadius;
            bool detectsPlayer = smellsPlayer || (clear && inBeam);
            bool lured = FollowVial(here, detectsPlayer || Time.time < chaseUntil);
            float speed = lured ? (vialReleaseTime >= 0 ? 0 : investigateSpeed) : ChooseTarget(here, detectsPlayer);
            if (!lured && Time.time >= nextPath) { FindPath(here, target); nextPath = Time.time + .4f; }
            Vector2 next = pathFound ? pathDestination : here;
            if (pathIndex < path.Count)
            {
                if (Vector2.Distance(here, path[pathIndex]) < .2f) pathIndex++;
                if (pathIndex < path.Count) next = path[pathIndex];
            }

            Vector2 delta = Vector2.ClampMagnitude(next - here, speed * Time.fixedDeltaTime);
            Vector2 moved = Motion.Move(here, delta, .34f, obstacles);
            transform.position = new Vector3(moved.x, moved.y, transform.position.z);
            UpdatePatrolProgress(moved, !lured && Time.time >= chaseUntil &&
                Time.time > alertUntil && !followingTrail);
            UpdateBlockedScream(moved, !lured && Time.time < chaseUntil &&
                Vector2.Distance(moved, target) > .2f && !(distance < touchDistance && clear));
            bool chasing = !lured && Time.time < chaseUntil;
            if (chasing && (!wasChasing || ((moved - here).sqrMagnitude > .000001f && Time.time >= nextChaseVoice)))
            {
                nextChaseVoice = Time.time + Mathf.Max(.1f, chaseVoiceInterval);
                senses.CreatureChaseVoice(moved, chaseHearingRadius, chaseRevealRadius);
            }
            wasChasing = chasing;
            if (Time.time > nextScent)
            {
                nextScent = Time.time + .55f;
                scentTrail[scentIndex].transform.position = new Vector3(moved.x, moved.y, -.3f);
                scentBorn[scentIndex] = Time.time; scentIndex = (scentIndex + 1) % scentTrail.Length;
            }
            for (int i = 0; i < scentTrail.Length; i++)
            {
                float freshness = 1 - (Time.time - scentBorn[i]) / smellLifetime;
                scentTrail[i].enabled = freshness > 0;
                block.SetFloat("_Freshness", Mathf.Clamp01(freshness)); scentTrail[i].SetPropertyBlock(block);
            }
            if (!lured && distance < touchDistance && clear) session.Finish(false);
        }
        bool FollowVial(Vector2 here, bool chasing)
        {
            if (!player.VialPlaced) return false;
            Vector2 vial = player.vialMarker.transform.position;
            if (!distractedByVial)
            {
                if (!chasing || Vector2.Distance(here, vial) > vialSmellRadius) return false;
                if (!PlanVialApproach(here, vial)) return EndVialEffect();
                distractedByVial = true;
                vialApproachDeadline = Time.time + vialApproachSeconds;
                target = vial;
                followingTrail = false;
                chaseUntil = alertUntil = 0;
            }
            if (vialReleaseTime < 0)
            {
                if (Vector2.Distance(here, vial) < .45f && ClearSegment(here, vial))
                    vialReleaseTime = Time.time + vialHoldSeconds;
                else if (Time.time >= vialApproachDeadline || (Time.time >= nextPath && !PlanVialApproach(here, vial)))
                    return EndVialEffect();
                return true;
            }
            if (Time.time < vialReleaseTime) return true;
            return EndVialEffect();
        }
        bool PlanVialApproach(Vector2 here, Vector2 vial)
        {
            FindPath(here, vial);
            nextPath = Time.time + .4f;
            // Other investigations accept the nearest walkable cell. The lure needs a route to the vial itself.
            return pathFound && pathDestination == vial && !Physics2D.OverlapCircle(vial, .34f, obstacles);
        }
        bool EndVialEffect()
        {
            player.vialMarker.enabled = false;
            distractedByVial = false;
            vialReleaseTime = -1;
            nextPath = 0;
            return false;
        }
        void UpdateBlockedScream(Vector2 position, bool pursuing)
        {
            if (screamed && Vector2.Distance(position, screamPosition) >= .5f) screamed = false;
            if (!pursuing)
            {
                watchingProgress = false;
                return;
            }
            if (!watchingProgress || Vector2.Distance(position, progressAnchor) >= .15f)
            {
                watchingProgress = true;
                progressAnchor = position;
                lastProgressTime = Time.time;
            }
            if (screamed || Time.time - lastProgressTime < blockedScreamDelay) return;
            screamed = true;
            screamPosition = position;
            senses.CreatureScream(position, screamHearingRadius);
            nextChaseVoice = Time.time + Mathf.Max(.1f, chaseVoiceInterval);
        }

        float ChooseTarget(Vector2 here, bool detectsPlayer)
        {
            if (detectsPlayer) { chaseUntil = Time.time + 2.2f; followingTrail = false; trailSearchUntil = -1; }
            bool chasing = Time.time < chaseUntil;
            if (detectsPlayer) target = player.transform.position;
            // During chase memory retain the last detected position, never track an unseen player.
            if (!chasing && player.scentTrail && player.scentTrail.Freshest(here, smellRadius, lastPlayerScent, out var trace, out int sequence))
            {
                lastPlayerScent = sequence; followingTrail = true; trailSearchUntil = -1;
                target = lastTrailPosition = trace; nextPath = 0;
            }
            if (!chasing && followingTrail)
            {
                if (trailSearchUntil < 0 && (Vector2.Distance(here, lastTrailPosition) < .55f || (Time.time < nextPath && !pathFound)))
                    trailSearchUntil = Time.time + trailSearchSeconds;
                if (trailSearchUntil >= 0)
                {
                    if (Time.time >= trailSearchUntil) { followingTrail = false; alertUntil = 0; }
                    else if (Time.time >= nextTrailLook)
                    {
                        nextTrailLook = Time.time + .8f;
                        int firstCell = Random.Range(0, walkable.Length);
                        for (int attempt = 0; attempt < walkable.Length; attempt++)
                        {
                            int cell = (firstCell + attempt) % walkable.Length;
                            if (!walkable[cell] || Vector2.Distance(Position(cell), lastTrailPosition) > 2 || !ClearSegment(here, Position(cell))) continue;
                            target = Position(cell); nextPath = 0; break;
                        }
                    }
                }
            }
            if (Time.time > alertUntil && !chasing && !followingTrail)
            {
                Vector2 destination = recoveringPatrol ? recoveryDestination : (Vector2)patrol[patrolIndex].position;
                if (Vector2.Distance(here, destination) < .55f)
                {
                    recoveringPatrol = false;
                    patrolIndex = (patrolIndex + 1) % patrol.Length;
                    nextPath = 0;
                }
                target = recoveringPatrol ? recoveryDestination : (Vector2)patrol[patrolIndex].position;
            }
            return chasing ? chaseSpeed : followingTrail || Time.time < alertUntil ? investigateSpeed : patrolSpeed;
        }
        void UpdatePatrolProgress(Vector2 here, bool patrolling)
        {
            if (!patrolling)
            {
                watchingPatrol = recoveringPatrol = false;
                return;
            }
            if (!watchingPatrol || Vector2.Distance(here, patrolProgressAnchor) >= .15f)
            {
                watchingPatrol = true;
                patrolProgressAnchor = here;
                lastPatrolProgress = Time.time;
            }
            if (Time.time - lastPatrolProgress < patrolStuckSeconds) return;
            lastPatrolProgress = Time.time;

            int start = Nearest(here, true);
            if (start < 0) return;
            // Explore this connected region once, using the same clearance as normal routes.
            int reachable = SearchGrid(start, -1);
            int chosen = -1, candidates = 0;
            for (int i = 0; i < reachable; i++)
            {
                Vector2 candidate = Position(queue[i]);
                if (Vector2.Distance(here, candidate) < 2 || Vector2.Distance(target, candidate) < .55f) continue;
                candidates++;
                if (Random.Range(0, candidates) == 0) chosen = queue[i];
            }
            if (chosen < 0) return;
            target = recoveryDestination = Position(chosen);
            recoveringPatrol = true;
            FindPath(here, target);
            nextPath = Time.time + .4f;
        }
        Vector2 Position(int i) => gridMin + new Vector2(i % width, i / width);
        int Nearest(Vector2 p, bool requireClearSegment = false)
        {
            int best = -1; float score = float.MaxValue;
            for (int i = 0; i < walkable.Length; i++)
            {
                if (!walkable[i]) continue;
                if (requireClearSegment && !ClearSegment(p, Position(i))) continue;
                float d = (Position(i) - p).sqrMagnitude;
                if (d < score) { score = d; best = i; }
            }
            return best;
        }
        void FindPath(Vector2 from, Vector2 to)
        {
            path.Clear(); pathIndex = 0; pathFound = false;
            int start = Nearest(from, true), end = Nearest(to);
            if (start < 0 || end < 0) return;
            SearchGrid(start, end);
            if (previous[end] < 0) return;
            pathFound = true;
            pathDestination = ClearSegment(Position(end), to) ? to : Position(end);
            for (int n = end; n != start; n = previous[n]) path.Add(Position(n));
            path.Reverse();
            // Route through the starting cell only when needed to avoid cutting a corner.
            // Always returning to that cell on every repath would make slow patrols oscillate.
            Vector2 first = path.Count > 0 ? path[0] : pathDestination;
            if (!ClearSegment(from, first)) path.Insert(0, Position(start));
        }
        int SearchGrid(int start, int end)
        {
            int head = 0, tail = 0;
            for (int i = 0; i < previous.Length; i++) previous[i] = -1;
            previous[start] = start; queue[tail++] = start;
            while (head < tail && (end < 0 || previous[end] < 0))
            {
                int n = queue[head++], x = n % width, y = n / width;
                if (x > 0) Visit(n - 1, n, ref tail);
                if (x < width - 1) Visit(n + 1, n, ref tail);
                if (y > 0) Visit(n - width, n, ref tail);
                if (y < height - 1) Visit(n + width, n, ref tail);
            }
            return tail;
        }
        void Visit(int n, int parent, ref int tail)
        {
            if (!walkable[n] || previous[n] >= 0) return;
            if (!ClearSegment(Position(parent), Position(n))) return;
            previous[n] = parent; queue[tail++] = n;
        }
        bool ClearSegment(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            return !Physics2D.CircleCast(from, .34f, delta.normalized, delta.magnitude, obstacles);
        }
    }
}
