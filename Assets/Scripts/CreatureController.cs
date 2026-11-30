using UnityEngine;
using System.Collections.Generic;

namespace ProjectLSD
{
    public sealed class CreatureController : MonoBehaviour
    {
        internal static readonly List<CreatureController> Active = new List<CreatureController>();
        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable()
        {
            Active.Remove(this);
            ClearScent();
            StopScreamAnimation();
        }
        public void ClearScent()
        {
            if (scentTrail != null) foreach (var mark in scentTrail) if (mark) mark.enabled = false;
            if (scentBorn != null)
                for (int i = 0; i < scentBorn.Length; i++) scentBorn[i] = float.NegativeInfinity;
            scentIndex = 0;
            nextScent = 0;
        }
        public bool IsChasing => isActiveAndEnabled && session && session.Playing && !distractedByVial && Time.time < chaseUntil;
        public SessionController session;
        public PlayerController player;
        public SensoryField senses;
        public Transform[] patrol;
        public Renderer[] scentTrail;
        [Header("Scent particle trail")]
        [Min(.05f)] public float scentTrailWidth = .65f;
        [Range(0, 1)] public float scentTrailDispersion = .45f;
        [Min(0), Tooltip("Outward spray speed in world units per second.")]
        public float scentSpraySpeed = .8f;
        [Min(.1f), Tooltip("Emission width relative to the monster's mesh width.")]
        public float scentEmissionWidthMultiplier = 1f;
        float scentEmissionWidth;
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
        static CreatureScreamAnimation screamAnimation;
        static readonly int LightTexture = Shader.PropertyToID("_LightTex");
        static readonly int SoundTexture = Shader.PropertyToID("_SoundTex");
        static readonly int ScentTexture = Shader.PropertyToID("_ScentTex");
        Renderer creatureVisual;
        MaterialPropertyBlock idleScreamProperties, screamProperties;
        float screamStarted;
        int screamFrame = -1;
        [Header("Smell detection")]
        [Min(0), Tooltip("Player detection radius in world units. Smell passes through walls; zero disables it.")]
        public float smellRadius = 4f;
        public float smellLifetime = 13;
        [Min(0), Tooltip("Search duration after reaching the last detected player scent mark.")]
        public float trailSearchSeconds = 3f;
        public float touchDistance = .62f;
        public LayerMask walls = 256;
        [Header("Navigation bounds — match the authored floor")]
        public Transform navigationOrigin;
        public Vector2 gridMin = FloorLayout.GridMin;
        public int width = FloorLayout.GridWidth, height = FloorLayout.GridHeight;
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
        bool distractedByVial, ignoredVial;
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
            if (!screamAnimation) screamAnimation = Resources.Load<CreatureScreamAnimation>("CreatureScream");
            creatureVisual = GetComponent<Renderer>();
            idleScreamProperties = new MaterialPropertyBlock();
            screamProperties = new MaterialPropertyBlock();
            var mesh = GetComponent<MeshFilter>();
            scentEmissionWidth = mesh && mesh.sharedMesh
                ? mesh.sharedMesh.bounds.size.x * Mathf.Abs(transform.lossyScale.x) * scentEmissionWidthMultiplier
                : scentTrailWidth;
            scentEmissionWidth = Mathf.Max(.05f, scentEmissionWidth);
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
            if (!lured && Time.time >= nextPath)
            {
                FindPath(here, target, Time.time < chaseUntil);
                nextPath = Time.time + .4f;
            }
            Vector2 next = pathFound ? pathDestination : here;
            if (pathIndex < path.Count)
            {
                if (Vector2.Distance(here, path[pathIndex]) < .2f) pathIndex++;
                if (pathIndex < path.Count) next = path[pathIndex];
            }

            Vector2 delta = Vector2.ClampMagnitude(next - here, speed * Time.fixedDeltaTime);
            Vector2 moved = Motion.Move(here, delta, .34f, obstacles);
            transform.position = new Vector3(moved.x, moved.y, transform.position.z);
            Vector2 movement = moved - here;
            if (movement.sqrMagnitude > .000001f)
                transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(movement.y, movement.x) * Mathf.Rad2Deg - 90);
            UpdatePatrolProgress(moved, !lured && Time.time >= chaseUntil &&
                Time.time > alertUntil && !followingTrail);
            UpdateBlockedScream(moved, !lured && Time.time < chaseUntil &&
                Vector2.Distance(moved, target) > .2f && !(distance < touchDistance && clear));
            bool chasing = !lured && Time.time < chaseUntil;
            if (chasing && (!wasChasing || ((moved - here).sqrMagnitude > .000001f && Time.time >= nextChaseVoice)))
            {
                nextChaseVoice = Time.time + Mathf.Max(.1f, chaseVoiceInterval);
                senses.CreatureChaseVoice(moved, chaseHearingRadius, chaseRevealRadius);
                StartScreamAnimation();
            }
            wasChasing = chasing;
            if (scentTrail.Length > 0 && movement.sqrMagnitude > .000001f && Time.time > nextScent)
            {
                nextScent = Time.time + Mathf.Max(.05f, smellLifetime / scentTrail.Length);
                var mark = scentTrail[scentIndex].transform;
                mark.position = new Vector3(moved.x, moved.y, -.3f);
                mark.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(movement.y, movement.x) * Mathf.Rad2Deg);
                float size = scentEmissionWidth * 3;
                var parentScale = mark.parent ? mark.parent.lossyScale : Vector3.one;
                mark.localScale = new Vector3(size / Mathf.Max(.001f, Mathf.Abs(parentScale.x)),
                    size / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), 1);
                scentBorn[scentIndex] = Time.time; scentIndex = (scentIndex + 1) % scentTrail.Length;
            }
            for (int i = 0; i < scentTrail.Length; i++)
            {
                float freshness = 1 - (Time.time - scentBorn[i]) / smellLifetime;
                scentTrail[i].enabled = freshness > 0;
                block.SetFloat("_Freshness", Mathf.Clamp01(freshness));
                block.SetFloat("_ScentSeed", i * 7.13f);
                block.SetFloat("_ScentDispersion", scentTrailDispersion);
                block.SetFloat("_ScentAge", Mathf.Max(0, Time.time - scentBorn[i]));
                block.SetFloat("_ScentSpeed", scentSpraySpeed / scentEmissionWidth);
                scentTrail[i].SetPropertyBlock(block);
            }
            if (!lured && Vector2.Distance(moved, player.transform.position) < touchDistance &&
                !Physics2D.Linecast(moved, player.transform.position, walls)) session.Finish(false);
        }
        bool FollowVial(Vector2 here, bool chasing)
        {
            if (!player.VialPlaced)
            {
                distractedByVial = false; vialReleaseTime = -1;
                return false;
            }
            if (ignoredVial) return false;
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
                {
                    vialReleaseTime = Time.time + vialHoldSeconds;
                    player.LimitVialLifetime(vialHoldSeconds);
                }
                else if (Time.time >= vialApproachDeadline || (Time.time >= nextPath && !PlanVialApproach(here, vial)))
                    return EndVialEffect();
                return true;
            }
            if (Time.time < vialReleaseTime) return true;
            return EndVialEffect(true);
        }
        bool PlanVialApproach(Vector2 here, Vector2 vial)
        {
            FindPath(here, vial);
            nextPath = Time.time + .4f;
            // Other investigations accept the nearest walkable cell. The lure needs a route to the vial itself.
            return pathFound && pathDestination == vial && !Physics2D.OverlapCircle(vial, .34f, obstacles);
        }
        bool EndVialEffect(bool consumed = false)
        {
            // An unreachable lure is ignored by this creature, not removed for the others.
            ignoredVial = true;
            if (consumed || Active.TrueForAll(c => c.ignoredVial)) player.vialMarker.enabled = false;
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
            StartScreamAnimation();
            nextChaseVoice = Time.time + Mathf.Max(.1f, chaseVoiceInterval);
        }

        void StartScreamAnimation()
        {
            if (!creatureVisual || !screamAnimation || screamAnimation.FrameCount == 0) return;
            if (screamFrame < 0)
            {
                creatureVisual.GetPropertyBlock(idleScreamProperties);
                creatureVisual.GetPropertyBlock(screamProperties);
            }
            screamStarted = Time.time;
            ApplyScreamFrame(0);
        }

        void LateUpdate()
        {
            if (screamFrame < 0 || !session || !session.Playing) return;
            int frame = Mathf.FloorToInt((Time.time - screamStarted) * Mathf.Max(1, screamAnimation.framesPerSecond));
            if (frame >= screamAnimation.FrameCount) StopScreamAnimation();
            else if (frame >= 0 && frame != screamFrame) ApplyScreamFrame(frame);
        }

        void ApplyScreamFrame(int frame)
        {
            screamFrame = frame;
            screamProperties.SetTexture(LightTexture, screamAnimation.sightFrames[frame]);
            screamProperties.SetTexture(SoundTexture, screamAnimation.hearingFrames[frame]);
            screamProperties.SetTexture(ScentTexture, screamAnimation.smellFrames[frame]);
            creatureVisual.SetPropertyBlock(screamProperties);
        }

        void StopScreamAnimation()
        {
            if (screamFrame >= 0 && creatureVisual) creatureVisual.SetPropertyBlock(idleScreamProperties);
            screamFrame = -1;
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
        Vector2 Position(int i)
        {
            Vector2 point = gridMin + new Vector2(i % width, i / width);
            return navigationOrigin ? (Vector2)navigationOrigin.TransformPoint(point) : point;
        }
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
        void FindPath(Vector2 from, Vector2 to, bool approachPlayer = false)
        {
            path.Clear(); pathIndex = 0; pathFound = false;
            // Chase to contact range, not necessarily to the player's centre: the
            // smaller player can stand at a corner that cannot contain our body.
            if (approachPlayer && TryContactDestination(from, to, out var direct))
            {
                pathFound = true; pathDestination = direct;
                return;
            }
            int start = Nearest(from, true), end = Nearest(to);
            if (start < 0 || end < 0) return;
            if (approachPlayer)
            {
                SearchGrid(start, -1);
                float best = float.PositiveInfinity;
                int contactCell = -1;
                Vector2 contact = default;
                for (int i = 0; i < walkable.Length; i++)
                {
                    if (previous[i] < 0 || Vector2.Distance(Position(i), to) > 2) continue;
                    if (!TryContactDestination(Position(i), to, out var candidate)) continue;
                    int steps = 0;
                    for (int n = i; n != start; n = previous[n]) steps++;
                    float cost = steps + Vector2.Distance(Position(i), candidate);
                    if (cost >= best) continue;
                    best = cost; contactCell = i; contact = candidate;
                }
                if (contactCell >= 0) { end = contactCell; pathDestination = contact; }
                else pathDestination = ClearSegment(Position(end), to) ? to : Position(end);
            }
            else
            {
                SearchGrid(start, end);
                pathDestination = ClearSegment(Position(end), to) ? to : Position(end);
            }
            if (previous[end] < 0) return;
            pathFound = true;
            for (int n = end; n != start; n = previous[n]) path.Add(Position(n));
            path.Reverse();
            // Route through the starting cell only when needed to avoid cutting a corner.
            // Always returning to that cell on every repath would make slow patrols oscillate.
            Vector2 first = path.Count > 0 ? path[0] : pathDestination;
            if (!ClearSegment(from, first)) path.Insert(0, Position(start));
        }
        bool TryContactDestination(Vector2 from, Vector2 playerPosition, out Vector2 destination)
        {
            destination = default;
            float reach = Mathf.Max(0, touchDistance - .04f);
            if (reach <= 0) return false;
            float angle = Mathf.Atan2(from.y - playerPosition.y, from.x - playerPosition.x);
            float best = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < 16; i++)
            {
                float a = angle + i * Mathf.PI * 2 / 16;
                Vector2 candidate = playerPosition + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * reach;
                float cost = (candidate - from).sqrMagnitude;
                if (cost >= best || Physics2D.OverlapCircle(candidate, .355f, obstacles)) continue;
                if (Physics2D.Linecast(candidate, playerPosition, walls) || !ClearSegment(from, candidate)) continue;
                best = cost; destination = candidate; found = true;
            }
            return found;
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
