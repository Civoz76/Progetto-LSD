using UnityEngine;

namespace ProjectLSD
{
    public sealed class Bolt : MonoBehaviour
    {
        public SessionController session;
        public SensoryField senses;
        public Renderer visual;
        public LayerMask walls = 256;
        public float lifetime = 3;
        [Range(.1f, 1)] public float bounceRetention = .72f;
        [Header("Sound vision reveal")]
        [Min(.01f), Tooltip("Radius revealed by each impact, in world units. Does not change creature hearing range.")]
        public float impactRevealRadius = 4.6f;
        [Min(.01f), Tooltip("Radius revealed by the final pulse, in world units. No pulse is emitted when falling into a hole.")]
        public float finalRevealRadius = 3f;
        [Header("Stair descent")]
        [Min(.05f), Tooltip("Seconds between the three simulated stair impacts.")]
        public float stairImpactInterval = .28f;
        public bool Active { get; private set; }
        public bool Falling { get; private set; }
        public bool Resting { get; private set; }
        bool Catchable => Active && bounces > 0 && !Resting && !Falling && !descendingStairs && session.Playing;
        MaterialPropertyBlock visualProperties;
        Vector2 velocity;
        Vector3 initialScale;
        float remaining, fallTime, fallDuration;
        int bounces;
        float travelLeft;
        bool floorHop;
        bool descendingStairs;
        int stairImpacts;
        float stairTimer;
        void Awake()
        {
            initialScale = transform.localScale; visual.enabled = false;
            visualProperties = new MaterialPropertyBlock();
        }
        void SetResting(bool resting)
        {
            Resting = resting;
            visual.GetPropertyBlock(visualProperties);
            visualProperties.SetFloat("_Resting", resting ? 1 : 0);
            visual.SetPropertyBlock(visualProperties);
        }
        public bool TryCollect(Vector2 collector, float range, int blockers)
        {
            if (!Active || !Resting || !session.Playing) return false;
            Vector2 position = transform.position;
            if ((position - collector).sqrMagnitude > range * range || Physics2D.Linecast(collector, position, blockers)) return false;
            Active = false; SetResting(false); visual.enabled = false;
            return true;
        }
        public void Launch(Vector3 position, Vector2 speed, float range = float.PositiveInfinity)
        {
            transform.position = new Vector3(position.x, position.y, -.45f);
            transform.localScale = initialScale;
            travelLeft = range; floorHop = false;
            velocity = speed; remaining = lifetime; bounces = 0; Falling = false; Active = true; visual.enabled = true;
            descendingStairs = false; stairImpacts = 0; stairTimer = 0;
            SetResting(false);
        }
        // Also catches when the player moves across a returning bolt between its own ticks.
        public bool TryCatchPlayerMovement(Vector2 from, Vector2 to, float playerRadius)
        {
            if (!Catchable || !SegmentCircle(from, to, transform.position, playerRadius + .09f, out var contact)) return false;
            if (Physics2D.Linecast(contact, transform.position, walls.value | FloorHole.Mask)) return false;
            StoreCaughtBolt();
            return true;
        }
        void StoreCaughtBolt()
        {
            Active = false; velocity = Vector2.zero; visual.enabled = false;
        }
        static bool SegmentCircle(Vector2 from, Vector2 to, Vector2 center, float radius, out Vector2 contact)
        {
            contact = from;
            Vector2 offset = from - center, delta = to - from;
            float c = offset.sqrMagnitude - radius * radius;
            if (c <= 0) return true;
            float a = delta.sqrMagnitude;
            if (a < .00000001f) return false;
            float b = Vector2.Dot(offset, delta), discriminant = b * b - a * c;
            if (discriminant < 0) return false;
            float t = (-b - Mathf.Sqrt(discriminant)) / a;
            if (t < 0 || t > 1) return false;
            contact = from + delta * t;
            return true;
        }
        void FixedUpdate()
        {
            if (!Active || !session.Playing) return;
            if (Resting) return; // Remains reserved in the pool until collected; no repeated echoes.
            float dt = Time.fixedDeltaTime;
            if (descendingStairs)
            {
                stairTimer -= dt;
                if (stairTimer <= 0)
                {
                    StairImpact();
                    if (stairImpacts >= 3) { descendingStairs = false; Active = false; }
                    else stairTimer += Mathf.Max(.05f, stairImpactInterval);
                }
                return;
            }
            if (Falling)
            {
                fallTime += dt;
                transform.localScale = initialScale * Mathf.Lerp(1, .03f, fallTime / fallDuration);
                if (fallTime >= fallDuration) { Active = false; Falling = false; visual.enabled = false; }
                return;
            }
            remaining -= dt;
            float distance = Mathf.Min(travelLeft, velocity.magnitude * dt);
            // Creature layer participates only in bolt impacts, not floor navigation or torch occlusion.
            RaycastHit2D hit = Physics2D.CircleCast(transform.position, .09f, velocity.normalized, distance, walls.value | (1 << 10));
            Vector2 next = (Vector2)transform.position + velocity.normalized * (hit.collider ? Mathf.Max(0, hit.distance - .012f) : distance);
            // Only test the segment up to the first wall, never a hole behind that wall.
            bool crossesHole = FloorHole.Crosses(transform.position, next, out var hole, out var entry);
            bool crossesStairs = session.CrossesStairEntrance(transform.position, next, out Vector2 stairEntry);
            Vector2 origin = transform.position;
            var player = session.player;
            if (Catchable && SegmentCircle(origin, next, player.transform.position, player.radius + .09f, out var catchPoint)
                && (!crossesHole || (catchPoint - origin).sqrMagnitude < (entry - origin).sqrMagnitude)
                && (!crossesStairs || (catchPoint - origin).sqrMagnitude < (stairEntry - origin).sqrMagnitude)
                && !Physics2D.Linecast(catchPoint, player.transform.position, walls.value | FloorHole.Mask))
            {
                StoreCaughtBolt();
                player.ReceiveCaughtBolt();
                return; // A catch produces no impact or end-of-flight echo.
            }
            if (crossesStairs && (!crossesHole ||
                (stairEntry - (Vector2)transform.position).sqrMagnitude < (entry - (Vector2)transform.position).sqrMagnitude))
            {
                transform.position = new Vector3(stairEntry.x, stairEntry.y, transform.position.z);
                velocity = Vector2.zero; visual.enabled = false;
                descendingStairs = true; stairTimer = Mathf.Max(.05f, stairImpactInterval);
                StairImpact();
                return;
            }
            if (crossesHole)
            {
                transform.position = new Vector3(entry.x, entry.y, transform.position.z);
                Falling = true; fallTime = 0; fallDuration = hole.fallDuration;
                velocity = Vector2.zero;
                var boltFall = session.atmosphereAudio ? session.atmosphereAudio.BoltFall : null;
                senses.PlayFallSound(entry, boltFall ? boltFall : hole.fallSound);
                return; // No floor-impact pulse, bounce or lifetime pulse in a void.
            }
            if (hit.collider)
            {
                transform.position += (Vector3)(velocity.normalized * Mathf.Max(0, hit.distance - .012f));
                velocity = Vector2.Reflect(velocity, hit.normal) * bounceRetention;
                senses.Pulse(transform.position, impactRevealRadius, 11, .62f, true);
                bounces++;
            }
            else transform.position = new Vector3(next.x, next.y, transform.position.z);
            travelLeft = Mathf.Max(0, travelLeft - Vector2.Distance(origin, next));
            if (travelLeft <= .0001f && !floorHop && remaining > 0 && bounces < 4)
            {
                senses.Pulse(transform.position, impactRevealRadius, 11, .62f, true);
                floorHop = true;
                travelLeft = .35f;
                velocity *= .35f;
                bounces++;
                return;
            }
            if (travelLeft <= .0001f || remaining <= 0 || bounces >= 4)
            {
                senses.Pulse(transform.position, finalRevealRadius, 7, .38f, true);
                velocity = Vector2.zero;
                SetResting(true);
            }
        }

        void StairImpact()
        {
            float attenuation = Mathf.Pow(.65f, stairImpacts);
            senses.Pulse(transform.position, impactRevealRadius * Mathf.Pow(.8f, stairImpacts),
                11 * attenuation, .62f * attenuation, true);
            stairImpacts++;
        }

    }
}
