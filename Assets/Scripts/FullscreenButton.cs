using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectLSD
{
    public sealed class FullscreenButton : Button
    {
        [SerializeField] TMP_Text label;
        bool wasFullscreen;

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
            if (wasFullscreen != Screen.fullScreen) RefreshLabel();
        }

        void RefreshLabel()
        {
            wasFullscreen = Screen.fullScreen;
            if (label) label.text = wasFullscreen ? "EXIT FULLSCREEN" : "FULLSCREEN";
        }

        void ToggleFullscreen() => Screen.fullScreen = !Screen.fullScreen;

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
