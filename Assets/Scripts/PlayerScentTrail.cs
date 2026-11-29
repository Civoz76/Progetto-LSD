using UnityEngine;

namespace ProjectLSD
{
    // Renderers are authored in each scene, never instantiated during gameplay.
    public sealed class PlayerScentTrail : MonoBehaviour
    {
        public Renderer[] marks;
        [Min(.1f)] public float spacing = .8f;
        [Min(.1f)] public float lifetime = 12f;
        [Min(.1f)] public float footprintSize = .7f;
        float[] born;
        int[] sequence;
        int cursor, latest;
        float travelled;
        MaterialPropertyBlock properties;
        void Awake()
        {
            born = new float[marks.Length]; sequence = new int[marks.Length];
            properties = new MaterialPropertyBlock();
            for (int i = 0; i < marks.Length; i++) { born[i] = float.NegativeInfinity; marks[i].enabled = false; }
        }
        public void RecordMovement(Vector2 from, Vector2 to, SensoryField senses)
        {
            Vector2 delta = to - from;
            float distance = delta.magnitude;
            if (distance <= .00001f || marks.Length == 0) return;
            float step = Mathf.Max(.1f, spacing), offset = step - travelled;
            while (offset <= distance)
            {
                Vector2 point = from + delta / distance * offset;
                marks[cursor].transform.position = new Vector3(point.x, point.y, -.32f);
                marks[cursor].transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - 90);
                marks[cursor].transform.localScale = new Vector3(footprintSize, footprintSize, 1);
                born[cursor] = Time.time; sequence[cursor] = ++latest;
                if (senses) senses.PlayerFootstep(point);
                cursor = (cursor + 1) % marks.Length;
                offset += step;
            }
            travelled = Mathf.Repeat(travelled + distance, step);
        }
        public bool Freshest(Vector2 observer, float radius, int afterSequence, out Vector2 point, out int foundSequence)
        {
            point = default; foundSequence = afterSequence;
            if (radius <= 0 || born == null) return false;
            for (int i = 0; i < marks.Length; i++)
            {
                if (sequence[i] <= foundSequence || Time.time - born[i] >= lifetime) continue;
                if (((Vector2)marks[i].transform.position - observer).sqrMagnitude > radius * radius) continue;
                point = marks[i].transform.position; foundSequence = sequence[i];
            }
            return foundSequence > afterSequence;
        }
        void LateUpdate()
        {
            for (int i = 0; i < marks.Length; i++)
            {
                float freshness = Mathf.Clamp01(1 - (Time.time - born[i]) / Mathf.Max(.1f, lifetime));
                marks[i].enabled = freshness > 0;
                if (freshness <= 0) continue;
                properties.SetFloat("_Freshness", freshness);
                properties.SetFloat("_FootSide", (sequence[i] - 1) % 2);
                marks[i].SetPropertyBlock(properties);
            }
        }
    }
}
