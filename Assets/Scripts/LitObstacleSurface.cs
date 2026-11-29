using UnityEngine;

namespace ProjectLSD
{
    // The collider still casts a shadow; only its own surface can see past that hit.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Renderer))]
    public sealed class LitObstacleSurface : MonoBehaviour
    {
        static int nextId;
        int id;
        public int SurfaceId => isActiveAndEnabled ? id : 0;
        void OnEnable()
        {
            if (id == 0) id = ++nextId;
            Apply(id);
        }
        void OnDisable() { Apply(0); }
        void Apply(int value)
        {
            var surface = GetComponent<Renderer>();
            var properties = new MaterialPropertyBlock();
            surface.GetPropertyBlock(properties);
            properties.SetFloat("_SurfaceId", value);
            surface.SetPropertyBlock(properties);
        }
        internal static int HitId(Collider2D collider)
        {
            return collider && collider.TryGetComponent<LitObstacleSurface>(out var surface) ? surface.SurfaceId : 0;
        }
    }
}
