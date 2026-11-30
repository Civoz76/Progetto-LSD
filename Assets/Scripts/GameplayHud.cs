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
            public Color batteryTextColor = Color.white;
            public Color boltTextColor = Color.white;
            public Color vialTextColor = Color.white;
            public Color batteryBarColor = Color.white;
            public Color boltBarColor = Color.white;
            public Color vialBarColor = Color.white;
            public Texture2D Inactive(int sense) => sense == 0 ? inactiveLight : sense == 1 ? inactiveSound : inactiveScent;
        }
        public SessionController session;
        public PlayerController player;
        [Tooltip("Internal sense order: Light, Sound, Scent.")]
        public Theme[] themes;
        [Min(1)] public float framesPerSecond = 8;
        [Min(0)] public float minimumAnimationWait = 2;
        [Min(0)] public float maximumAnimationWait = 4;
        public RawImage background, head, activeSense, nextSense, lastSense;
        public RawImage flashlight, bolt, vial;
        public Image batteryFill, boltFill, vialFill;
        [SerializeField] Image batteryReserveFill;
        public TMP_Text floorLabel, switchLabel, actionLabel, batteryLabel, boltLabel, vialLabel;
        public TMP_Text timer;
        int previousSense = -1;
        float headTime, senseTime;
        float nextValuesUpdate;
        void OnEnable()
        {
            // Restore full texture coordinates, including scenes saved with legacy Rect serialization.
            var fullTexture = new Rect(0, 0, 1, 1);
            foreach (var image in new[] { background, head, activeSense, nextSense, lastSense, flashlight, bolt, vial })
                if (image) image.uvRect = fullTexture;
            previousSense = -1;
            nextValuesUpdate = 0;
            string name = session.levelCatalog ? session.levelCatalog.Label(session.CurrentLevelPath) : System.IO.Path.GetFileNameWithoutExtension(session.CurrentLevelPath);
            int slash = name.IndexOf('/');
            if (slash >= 0) name = name.Substring(0, slash).Trim();
            if (name.StartsWith("Floor", System.StringComparison.OrdinalIgnoreCase))
                name = "Floor\n" + name.Substring(5).Trim();
            floorLabel.text = name;
        }
        void Update()
        {
            if (!player) return;
            int mode = player.Sense;
            if (themes == null || mode >= themes.Length) return;
            var theme = themes[mode];
            if (mode != previousSense)
            {
                previousSense = mode;
                headTime = senseTime = 0;
                nextValuesUpdate = 0;
                background.texture = theme.background;
                flashlight.texture = theme.flashlight; bolt.texture = theme.bolt; vial.texture = theme.vial;
                nextSense.texture = theme.Inactive((mode + 2) % 3);
                lastSense.texture = theme.Inactive((mode + 1) % 3);
                floorLabel.color = switchLabel.color = actionLabel.color = theme.textColor;
                batteryLabel.color = theme.batteryTextColor;
                boltLabel.color = theme.boltTextColor;
                vialLabel.color = theme.vialTextColor;
                batteryFill.color = theme.batteryBarColor;
                boltFill.color = theme.boltBarColor;
                vialFill.color = theme.vialBarColor;
                if (batteryReserveFill) batteryReserveFill.enabled = mode == 0;
            }
            float animationDelta = session.Playing ? Time.deltaTime : 0;
            UpdateAnimation(head, theme.head, ref headTime, animationDelta);
            UpdateAnimation(activeSense, theme.activeSense, ref senseTime, animationDelta);
            if (Time.unscaledTime < nextValuesUpdate) return;
            nextValuesUpdate = Time.unscaledTime + .1f;
            bool pad = PlayerController.UsingGamepad;
            switchLabel.text = pad ? "LB / RB" : "SHIFT";
            actionLabel.text = pad ? "LT / RT" : "LMB";
            batteryFill.fillAmount = player.Battery;
            if (batteryReserveFill && mode == 0)
                batteryReserveFill.fillAmount = Mathf.Min(player.Battery, player.minimumRechargePercent / 100f);
            boltFill.fillAmount = Mathf.Clamp01(player.BoltsRemaining / 3f);
            vialFill.fillAmount = player.HasVial ? 1 : player.VialRemainingFraction;
            batteryLabel.text = Mathf.CeilToInt(player.Battery * 100) + "%";
            boltLabel.text = player.BoltsRemaining.ToString();
            vialLabel.text = player.HasVial ? "1" : player.VialPlaced ? Mathf.CeilToInt(player.VialSecondsRemaining) + "s" : "0";
        }

        void UpdateAnimation(RawImage image, Texture2D[] frames, ref float time, float delta)
        {
            if (frames.Length == 0) return;
            int frame = Mathf.Max(0, Mathf.FloorToInt(time * framesPerSecond));
            if (frame >= frames.Length)
            {
                time = -Random.Range(minimumAnimationWait, Mathf.Max(minimumAnimationWait, maximumAnimationWait));
                frame = 0;
            }
            if (image.texture != frames[frame]) image.texture = frames[frame];
            time += delta;
        }
    }
}
