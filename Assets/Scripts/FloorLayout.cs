using UnityEngine;

namespace ProjectLSD
{
    public static class FloorLayout
    {
        public const float Width = 29;
        public const float Height = 18;
        public const int GridWidth = 27;
        public const int GridHeight = 17;
        public const int CellCount = GridWidth * GridHeight;
        public static readonly Vector2 GridMin = new Vector2(-13, -8);
    }
}
