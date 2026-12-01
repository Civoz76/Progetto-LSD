using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace ProjectLSD
{
    public sealed class FullscreenButton : Button
    {
        [SerializeField] TMP_Text label;
        bool wasFullscreen;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int ProjectLSD_IsFullscreen();
        [DllImport("__Internal")] static extern void ProjectLSD_ToggleFullscreen();
        static bool IsFullscreen => ProjectLSD_IsFullscreen() != 0;
#else
        static bool IsFullscreen => Screen.fullScreen;
#endif

        protected override void OnEnable()
        {
            base.OnEnable();
            RefreshLabel();
            onClick.AddListener(ToggleFullscreen);
        }

        protected override void OnDisable()
        {
            onClick.RemoveListener(ToggleFullscreen);
            base.OnDisable();
        }

        void Update()
        {
            if (wasFullscreen != IsFullscreen) RefreshLabel();
        }

        void RefreshLabel()
        {
            wasFullscreen = IsFullscreen;
            if (label) label.text = wasFullscreen ? "EXIT FULLSCREEN" : "FULLSCREEN";
        }

        void ToggleFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            ProjectLSD_ToggleFullscreen();
#else
            Screen.fullScreen = !Screen.fullScreen;
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            // Queue the browser request before the matching pointer release.
            if (eventData.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable())
                onClick.Invoke();
        }

        public override void OnPointerClick(PointerEventData eventData) { }
#endif
    }
}
