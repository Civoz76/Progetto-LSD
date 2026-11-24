using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLSD
{
    // A single UI mesh on an authored scene object. Labels remain editable children.
    public sealed class SenseWheel : MaskableGraphic
    {
        public int Selected { get; private set; }
        public TMP_Text instructionLabel;
        Vector2 direction;

        public void Open(int current)
        {
            Selected = current;
            direction = Vector2.zero;
            if (instructionLabel) instructionLabel.text = PlayerController.UsingGamepad
                ? "RIGHT STICK / RELEASE TO SELECT" : "MOVE MOUSE / RELEASE TO SELECT";
            gameObject.SetActive(true);
            SetVerticesDirty();
        }

        public void Move(Vector2 delta)
        {
            Point(Vector2.ClampMagnitude(direction + delta, 80));
        }

        public void Point(Vector2 value)
        {
            direction = value;
            if (direction.sqrMagnitude < 64) return;
            float clockwise = Mathf.Repeat(90 - Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 60, 360);
            int sector = Mathf.FloorToInt(clockwise / 120);
            int next = sector == 0 ? 0 : 3 - sector;
            if (next == Selected) return;
            Selected = next;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f;
            Vector2 center = rectTransform.rect.center;
            for (int sector = 0; sector < 3; sector++)
            {
                Color tint = sector == 0 ? new Color(.85f, .65f, .15f) :
                    sector == 1 ? new Color(.45f, .75f, .15f) : new Color(.65f, .7f, .75f);
                int sense = sector == 0 ? 0 : 3 - sector;
                tint *= sense == Selected ? .85f : .22f;
                tint.a = .97f;
                for (int segment = 0; segment < 24; segment++)
                {
                    float start = (150 - sector * 120 - 2 - segment * (116f / 24)) * Mathf.Deg2Rad;
                    float end = start - (116f / 24) * Mathf.Deg2Rad;
                    int index = mesh.currentVertCount;
                    mesh.AddVert(center, tint, Vector2.zero);
                    mesh.AddVert(center + new Vector2(Mathf.Cos(start), Mathf.Sin(start)) * radius, tint, Vector2.zero);
                    mesh.AddVert(center + new Vector2(Mathf.Cos(end), Mathf.Sin(end)) * radius, tint, Vector2.zero);
                    mesh.AddTriangle(index, index + 1, index + 2);
                }
            }
        }
    }
}
