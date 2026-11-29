using UnityEngine;

namespace ProjectLSD
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Project LSD/Floor Hole")]
    public sealed class FloorHole : MonoBehaviour
    {
        public const int Layer = 9;
        public const int Mask = 1 << Layer;
        [Tooltip("Resize with Transform Scale X/Y. The collider follows the opening; the rectangular prefab has a safe striped rim.")]
        [Min(.1f)] public float fallDuration = .55f;
        public AudioClip fallSound;

        void Awake() { if (fallSound) fallSound.LoadAudioData(); }

        // Sweep the entire travelled segment: a fast bolt must not jump over a narrow opening.
        // Use the centre/feet of the player, so merely brushing the rim is not fatal.
        public static bool Crosses(Vector2 from, Vector2 to, out FloorHole hole, out Vector2 entry)
        {
            var inside = Physics2D.OverlapPoint(from, Mask);
            if (inside && inside.TryGetComponent(out hole)) { entry = from; return true; }
            var hit = Physics2D.Linecast(from, to, Mask);
            if (hit.collider && hit.collider.TryGetComponent(out hole)) { entry = hit.point; return true; }
            hole = null; entry = to; return false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1, .65f, .2f, 1);
            Gizmos.matrix = transform.localToWorldMatrix;
            var opening = GetComponent<BoxCollider2D>();
            if (opening) Gizmos.DrawWireCube(opening.offset, opening.size);
            var polygon = GetComponent<PolygonCollider2D>();
            if (polygon)
                for (int path = 0; path < polygon.pathCount; path++)
                {
                    var points = polygon.GetPath(path);
                    for (int i = 0; i < points.Length; i++)
                        Gizmos.DrawLine(points[i] + polygon.offset, points[(i + 1) % points.Length] + polygon.offset);
                }
        }
    }
}
