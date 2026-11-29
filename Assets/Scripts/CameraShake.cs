using UnityEngine;

namespace ProjectLSD
{
    public sealed class CameraShake : MonoBehaviour
    {
        public Camera viewCamera;
        public SessionController session;
        public RectTransform introPanel;
        [Min(0)] public float introDuration = 1.2f;
        [Min(0)] public float introStrength = .12f;
        [Min(0)] public float introPanelPixels = 14;
        [Min(0)] public float screamDuration = .45f;
        [Min(0)] public float screamStrength = .09f;
        [Min(0), Tooltip("Additional gain for the first scream, independent of the intro shake.")]
        public float screamGain = 2.5f;
        [Min(1)] public float frequency = 24;
        float elapsed, duration, strength;
        Vector3 cameraOffset;
        Vector2 panelOffset;
        bool intro, firstScreamUsed;
        public void PlayIntro() { StartShake(introDuration, introStrength, true); }
        public void PlayFirstScream()
        {
            if (firstScreamUsed || !session || !session.Playing) return;
            if (!viewCamera || screamDuration <= 0 || screamStrength * screamGain <= 0) return;
            firstScreamUsed = true;
            StartShake(screamDuration, screamStrength * screamGain, false);
        }
        void StartShake(float seconds, float amount, bool inIntro)
        {
            StopShake();
            duration = seconds; strength = amount; elapsed = 0; intro = inIntro;
        }
        public void StopShake()
        {
            RemoveOffset();
            duration = 0;
        }
        void RemoveOffset()
        {
            if (viewCamera) viewCamera.transform.localPosition -= cameraOffset;
            if (introPanel) introPanel.anchoredPosition -= panelOffset;
            cameraOffset = Vector3.zero; panelOffset = Vector2.zero;
        }
        void LateUpdate()
        {
            RemoveOffset();
            if (duration <= 0) return;
            if ((!intro && (!session || !session.Playing)) ||
                (intro && (!introPanel || !introPanel.gameObject.activeInHierarchy)))
            { duration = 0; return; }
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= duration) { duration = 0; return; }
            float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.2f, 1, elapsed / duration));
            float t = elapsed * frequency;
            Vector2 noise = new Vector2(Mathf.Cos(t * 2.39996f), Mathf.Sin(t * 3.88322f)) * fade;
            cameraOffset = new Vector3(noise.x, noise.y, 0) * strength;
            if (viewCamera) viewCamera.transform.localPosition += cameraOffset;
            if (intro && introPanel)
            {
                panelOffset = noise * introPanelPixels;
                introPanel.anchoredPosition += panelOffset;
            }
        }
        void OnDisable() { StopShake(); }
    }
}
