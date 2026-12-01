using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectLSD
{
    [AddComponentMenu("Project LSD/Menu Focus Outline")]
    public sealed class MenuFocusOutline : Graphic
    {
        // The shared canvas uses a 1920 × 1080 reference resolution.
        const float CanvasUnitsPerPixel = 3f;

        [SerializeField, Min(1f)] float outlineWidth = 2f;
        [SerializeField, Min(0f)] float keylineWidth = 1f;
        [SerializeField] Color keylineColor = new Color32(9, 15, 23, 255);

        readonly Vector3[] corners = new Vector3[4];
        GameObject selected;
        Button selectedButton;
        Rect bounds;

        void LateUpdate()
        {
            var eventSystem = EventSystem.current;
            var current = eventSystem ? eventSystem.currentSelectedGameObject : null;
            if (current != selected)
            {
                selected = current;
                selectedButton = selected ? selected.GetComponent<Button>() : null;
            }

            var nextBounds = new Rect();
            if (selectedButton && selectedButton.IsActive() && selectedButton.IsInteractable() &&
                selectedButton.transform.IsChildOf(rectTransform.parent))
            {
                var target = selectedButton.targetGraphic;
                var targetRect = target && target.isActiveAndEnabled
                    ? target.rectTransform
                    : (RectTransform)selectedButton.transform;

                targetRect.GetWorldCorners(corners);
                Vector2 min = rectTransform.InverseTransformPoint(corners[0]);
                Vector2 max = min;
                for (int i = 1; i < corners.Length; i++)
                {
                    Vector2 point = rectTransform.InverseTransformPoint(corners[i]);
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                nextBounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }

            if (bounds == nextBounds) return;
            bounds = nextBounds;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (bounds.width <= 0f || bounds.height <= 0f) return;

            var innerEdge = AddBorder(mesh, bounds, keylineWidth * CanvasUnitsPerPixel, keylineColor);
            AddBorder(mesh, innerEdge, outlineWidth * CanvasUnitsPerPixel, color);
        }

        static Rect AddBorder(VertexHelper mesh, Rect inside, float width, Color32 tint)
        {
            if (width <= 0f) return inside;

            var outside = Rect.MinMaxRect(inside.xMin - width, inside.yMin - width,
                                          inside.xMax + width, inside.yMax + width);
            AddQuad(mesh, outside.xMin, outside.yMin, outside.xMax, inside.yMin, tint);
            AddQuad(mesh, outside.xMin, inside.yMax, outside.xMax, outside.yMax, tint);
            AddQuad(mesh, outside.xMin, inside.yMin, inside.xMin, inside.yMax, tint);
            AddQuad(mesh, inside.xMax, inside.yMin, outside.xMax, inside.yMax, tint);
            return outside;
        }

        static void AddQuad(VertexHelper mesh, float xMin, float yMin, float xMax, float yMax, Color32 tint)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(new Vector3(xMin, yMin), tint, Vector2.zero);
            mesh.AddVert(new Vector3(xMin, yMax), tint, Vector2.zero);
            mesh.AddVert(new Vector3(xMax, yMax), tint, Vector2.zero);
            mesh.AddVert(new Vector3(xMax, yMin), tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first + 2, first + 3, first);
        }
    }
}
