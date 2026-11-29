using System.Collections.Generic;
using UnityEngine;

namespace ProjectLSD
{
    public sealed class WindowLight : MonoBehaviour
    {
        [Range(.1f, 30)] public float range = 8;
        [Range(5, 75)] public float halfAngle = 25;
        [Range(0, 5), Tooltip("Opening width in world units. The beam points along local Y (green arrow).")]
        public float openingWidth = 1.5f;
        [Range(0, 1)] public float intensity = 1;
        public LayerMask walls = 256;
        internal const int Limit = 8, Rays = 256;
        static readonly List<WindowLight> active = new List<WindowLight>();
        static readonly Vector4[] poses = new Vector4[Limit], settings = new Vector4[Limit];
        static readonly Color32[] pixels = new Color32[Rays * Limit];
        static Texture2D shadows;
        static float nextRefresh;
        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            nextRefresh = 0;
            if (active.Count > Limit) Debug.LogWarning("Only the first eight active windows illuminate the level.", this);
        }
        void OnDisable() { active.Remove(this); nextRefresh = 0; }
        internal static void UpdateShader()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .1f;
            int count = Mathf.Min(Limit, active.Count);
            Shader.SetGlobalInt("_WindowCount", count);
            if (count == 0) return;
            if (!shadows)
            {
                shadows = new Texture2D(Rays, Limit, TextureFormat.RGBA32, false, true);
                shadows.wrapMode = TextureWrapMode.Clamp;
                shadows.filterMode = FilterMode.Point;
            }
            for (int n = 0; n < count; n++)
            {
                var window = active[n];
                Vector2 forward = window.transform.up, right = window.transform.right;
                Vector2 origin = window.transform.position;
                float halfAngle = Mathf.Clamp(window.halfAngle, 5, 75) * Mathf.Deg2Rad;
                float width = Mathf.Clamp(window.openingWidth, 0, 5);
                float length = Mathf.Clamp(window.range, .1f, 30);
                float setback = width * .5f / Mathf.Tan(halfAngle);
                poses[n] = new Vector4(origin.x, origin.y, forward.x, forward.y);
                settings[n] = new Vector4(length, halfAngle, setback, window.intensity);
                for (int i = 0; i < Rays; i++)
                {
                    float angle = ((i + .5f) / Rays * 2 - 1) * halfAngle;
                    float cosine = Mathf.Cos(angle);
                    Vector2 direction = forward * cosine + right * Mathf.Sin(angle);
                    Vector2 start = origin + right * (setback * Mathf.Tan(angle));
                    float distance = length / cosine;
                    var hit = Physics2D.Raycast(start, direction, distance, window.walls);
                    float visible = setback / cosine + (hit.collider ? hit.distance : distance);
                    int packed = Mathf.RoundToInt(Mathf.Clamp01(visible / 256) * 65535);
                    int surfaceId = LitObstacleSurface.HitId(hit.collider);
                    pixels[n * Rays + i] = new Color32((byte)(packed >> 8), (byte)(packed & 255), (byte)(surfaceId >> 8), (byte)(surfaceId & 255));
                }
            }
            shadows.SetPixels32(pixels); shadows.Apply(false, false);
            Shader.SetGlobalTexture("_WindowShadows", shadows);
            Shader.SetGlobalVectorArray("_WindowPoses", poses);
            Shader.SetGlobalVectorArray("_WindowSettings", settings);
        }
        internal static bool Illuminates(Vector2 point)
        {
            for (int n = 0; n < Mathf.Min(Limit, active.Count); n++)
            {
                var window = active[n];
                Vector2 origin = window.transform.position, forward = window.transform.up, right = window.transform.right;
                Vector2 delta = point - origin;
                float depth = Vector2.Dot(delta, forward);
                float length = Mathf.Clamp(window.range, .1f, 30);
                if (depth < 0 || depth >= length * .95f || window.intensity <= .05f) continue;
                float tangent = Mathf.Tan(Mathf.Clamp(window.halfAngle, 5, 75) * Mathf.Deg2Rad);
                float setback = Mathf.Clamp(window.openingWidth, 0, 5) * .5f / tangent;
                float side = Vector2.Dot(delta, right);
                if (Mathf.Abs(side) > (depth + setback) * tangent) continue;
                Vector2 start = origin + right * (side * setback / Mathf.Max(.0001f, depth + setback));
                if (!Physics2D.Linecast(start, point, window.walls)) return true;
            }
            return false;
        }
        internal static void ReleaseShader()
        {
            Shader.SetGlobalInt("_WindowCount", 0);
            if (shadows) Destroy(shadows);
            shadows = null; nextRefresh = 0;
        }
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1, .85f, .3f, .8f);
            Vector3 side = transform.right * openingWidth * .5f;
            Vector3 endSide = transform.right * (openingWidth * .5f + range * Mathf.Tan(halfAngle * Mathf.Deg2Rad));
            Vector3 end = transform.position + transform.up * range;
            Gizmos.DrawLine(transform.position - side, transform.position + side);
            Gizmos.DrawLine(transform.position - side, end - endSide);
            Gizmos.DrawLine(transform.position + side, end + endSide);
            Gizmos.DrawLine(end - endSide, end + endSide);
        }
    }
}
