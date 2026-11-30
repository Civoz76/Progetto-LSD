using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLSD
{
    public sealed class SenseWheel : MonoBehaviour
    {
        [Serializable]
        public sealed class Sector
        {
            public RawImage artwork;
            public TMP_Text label;
            public Texture2D inactive;
            public Texture2D[] activeFrames;
        }

        public int Selected { get; private set; }
        public TMP_Text instructionLabel;
        [SerializeField, Min(1)] float framesPerSecond = 8;
        [SerializeField, Tooltip("Order: Light, Decibel, Scent.")] Sector[] sectors = Array.Empty<Sector>();
        Vector2 direction;
        float animationTime;

        public void Open(int current)
        {
            Selected = current;
            direction = Vector2.zero;
            if (instructionLabel) instructionLabel.text = PlayerController.UsingGamepad
                ? "RIGHT STICK / RELEASE TO SELECT" : "MOVE MOUSE / RELEASE TO SELECT";
            gameObject.SetActive(true);
            RefreshSectors();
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
            RefreshSectors();
        }

        void RefreshSectors()
        {
            animationTime = 0;
            for (int i = 0; i < sectors.Length; i++)
            {
                var sector = sectors[i];
                bool active = i == Selected;
                sector.artwork.texture = active ? sector.activeFrames[0] : sector.inactive;
                sector.artwork.color = active ? Color.white : new Color(.45f, .45f, .45f);
                sector.label.alpha = active ? 1f : .65f;
            }
        }

        void Update()
        {
            if (Selected >= sectors.Length) return;
            var sector = sectors[Selected];
            // The wheel stays animated while it pauses gameplay.
            animationTime += Time.unscaledDeltaTime;
            int frame = Mathf.FloorToInt(animationTime * framesPerSecond) % sector.activeFrames.Length;
            sector.artwork.texture = sector.activeFrames[frame];
        }
    }
}
