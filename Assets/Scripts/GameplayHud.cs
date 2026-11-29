using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLSD
{
    public sealed class GameplayHud : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Theme
        {
            public Texture2D background;
            public Texture2D[] head, activeSense;
            public Texture2D inactiveLight, inactiveSound, inactiveScent;
            public Texture2D flashlight, bolt, vial;
            public Color textColor = Color.white;
            public Color barColor = Color.white;
            public Texture2D Inactive(int sense) => sense == 0 ? inactiveLight : sense == 1 ? inactiveSound : inactiveScent;
        }
        public SessionController session;
        public PlayerController player;
        [Tooltip("Internal sense order: Light, Sound, Scent.")]
        public Theme[] themes;
        [Min(1)] public float framesPerSecond = 8;
        public RawImage background, head, activeSense, nextSense, lastSense;
        public RawImage flashlight, bolt, vial;
        public Image batteryFill, boltFill, vialFill;
        public TMP_Text floorLabel, switchLabel, actionLabel, batteryLabel, boltLabel, vialLabel;
        public TMP_Text timer;
        int previousSense = -1, previousFrame = -1;
        float animationTime;
        float nextValuesUpdate;
        void OnEnable()
        {
            // Restore full texture coordinates, including scenes saved with legacy Rect serialization.
            var fullTexture = new Rect(0, 0, 1, 1);
            foreach (var image in new[] { background, head, activeSense, nextSense, lastSense, flashlight, bolt, vial })
                if (image) image.uvRect = fullTexture;
            previousSense = previousFrame = -1;
            animationTime = 0;
            nextValuesUpdate = 0;
            string name = session.levelCatalog ? session.levelCatalog.Label(gameObject.scene.path) : gameObject.scene.name;
            int slash = name.IndexOf('/');
            if (slash >= 0) name = name.Substring(0, slash).Trim();
            if (name.StartsWith("Floor", System.StringComparison.OrdinalIgnoreCase))
                name = "Floor\n" + name.Substring(5).Trim();
            floorLabel.text = name;
        }
        void Update()
        {
            int mode = player.Sense;
            if (themes == null || mode >= themes.Length) return;
            var theme = themes[mode];
            if (mode != previousSense)
            {
                previousSense = mode; previousFrame = -1; animationTime = 0;
                nextValuesUpdate = 0;
                background.texture = theme.background;
                flashlight.texture = theme.flashlight; bolt.texture = theme.bolt; vial.texture = theme.vial;
                nextSense.texture = theme.Inactive((mode + 2) % 3);
                lastSense.texture = theme.Inactive((mode + 1) % 3);
                foreach (var label in new[] { floorLabel, switchLabel, actionLabel, batteryLabel, boltLabel, vialLabel })
                    label.color = theme.textColor;
                batteryFill.color = boltFill.color = vialFill.color = theme.barColor;
            }
            if (session.Playing) animationTime += Time.deltaTime;
            int frame = Mathf.FloorToInt(animationTime * framesPerSecond);
            if (frame != previousFrame)
            {
                previousFrame = frame;
                if (theme.head.Length > 0) head.texture = theme.head[frame % theme.head.Length];
                if (theme.activeSense.Length > 0) activeSense.texture = theme.activeSense[frame % theme.activeSense.Length];
            }
            if (Time.unscaledTime < nextValuesUpdate) return;
            nextValuesUpdate = Time.unscaledTime + .1f;
            bool pad = PlayerController.UsingGamepad;
            switchLabel.text = pad ? "LB / B" : "SHIFT";
            actionLabel.text = pad ? "RT / A" : "LMB";
            batteryFill.fillAmount = player.Battery;
            boltFill.fillAmount = Mathf.Clamp01(player.BoltsRemaining / 3f);
            vialFill.fillAmount = player.HasVial ? 1 : player.VialRemainingFraction;
            batteryLabel.text = Mathf.CeilToInt(player.Battery * 100) + "%";
            boltLabel.text = player.BoltsRemaining.ToString();
            vialLabel.text = player.HasVial ? "1" : player.VialPlaced ? Mathf.CeilToInt(player.VialSecondsRemaining) + "s" : "0";
        }
    }
}
