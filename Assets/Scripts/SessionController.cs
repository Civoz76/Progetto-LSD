using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using System.Collections;

namespace ProjectLSD
{
    public sealed class SessionController : MonoBehaviour
    {
        [Header("Input")]
        public InputActionAsset inputActions;
        [Header("Scene references")]
        public GameObject home, hud, result;
        public LevelIntro levelIntro;
        public CameraShake cameraShake;
        public GameplayHud gameplayHud;
        public TMP_Text resultTitle, resultBody, resultButtonLabel, status, batteryLabel, hint;
        public TMP_Text timerLabel, versionLabel;
        public LevelCatalog levelCatalog;
        public TMP_Text[] levelLabels = new TMP_Text[0];
        public static bool LayeredSenses { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTestMode() { LayeredSenses = false; }
        public Button layeredButton;
        public TMP_Text layeredLabel, controlsLabel, homeControls, homeSwitch;
        string standardHomeControls, standardHomeSwitch;
        bool promptsGamepad;
        void RefreshTestMode()
        {
            layeredLabel.text = LayeredSenses ? "LAYERED SENSES: ON" : "LAYERED SENSES: OFF";
            controlsLabel.text = "WASD MOVE\nMOUSE AIM\nLMB ACTION\nSHIFT SENSE\n" + (LayeredSenses ? "RMB LIGHT\n" : "HOLD: WHEEL\n") + "ESC PAUSE";
            homeControls.text = LayeredSenses ? "WASD to move. Left click throws a bolt in SOUND or drops a vial in SCENT." : standardHomeControls;
            homeSwitch.text = LayeredSenses ? "Shift switches SOUND / SCENT. Right click toggles the flashlight." : standardHomeSwitch;
            promptsGamepad = PlayerController.UsingGamepad;
            if (promptsGamepad)
            {
                controlsLabel.text = "LS MOVE\nRS AIM\nRT/A ACTION\nR2/X ACTION\nLB/B SENSE\nL1/O SENSE\n" + (LayeredSenses ? "RB/R1 LIGHT\n" : "HOLD: WHEEL\n") + "START PAUSE";
                homeControls.text = "Left stick moves. Right stick aims. RT / R2 or A / X uses the active sense.";
                homeSwitch.text = LayeredSenses
                    ? "LB / L1 or B / O changes sense. RB / R1 toggles the flashlight."
                    : "Tap LB / L1 or B / O to cycle senses. Hold, choose with right stick, then release.";
            }
        }
        public Button startButton, resultButton, homeButton;
        public Image batteryFill;
        public RectTransform throwChargeTrack, throwChargeFill;
        public void ShowThrowCharge(bool visible, float fraction)
        {
            if (!throwChargeTrack || !throwChargeFill) return;
            throwChargeTrack.gameObject.SetActive(visible);
            throwChargeFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                throwChargeTrack.rect.width * Mathf.Clamp01(fraction));
        }
        public PlayerController player;
        public Transform exit;
        // The open edge of the stairs is local +Y. All other edges have authored walls.
        public bool CrossesStairEntrance(Vector2 from, Vector2 to, out Vector2 entry)
        {
            entry = to;
            if (!exit || !exit.gameObject.activeInHierarchy) return false;
            Vector2 a = exit.InverseTransformPoint(from);
            Vector2 b = exit.InverseTransformPoint(to);
            if (a.y < .5f || b.y > .5f || b.y >= a.y) return false;
            float t = (.5f - a.y) / (b.y - a.y);
            if (Mathf.Abs(Mathf.Lerp(a.x, b.x, t)) >= .45f) return false;
            entry = Vector2.Lerp(from, to, t);
            return true;
        }
        public bool Playing { get; private set; }
        // A menu click must never also throw a bolt in the world on that frame.
        public bool AcceptGameplayInput => Playing && Time.frameCount > gameplayEnabledFrame;
        int gameplayEnabledFrame;
        InputActionMap systemActions;
        InputAction pauseAction;
        InputAction cancelAction;
        bool paused, finished, falling;
        bool won;
        string nextLevel;
        static bool startAfterReload;
        static string requestedLevel;
        float startTime, nextHud;
        float elapsedTime;
        static string FormatTime(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00") + "." + Mathf.FloorToInt((seconds - total) * 10);
        }
        void Awake()
        {
            if (!levelCatalog) levelCatalog = LevelCatalog.Default;
#if UNITY_EDITOR
            if (levelCatalog) levelCatalog.RefreshPaths();
#endif
            if (levelCatalog)
                foreach (var label in levelLabels)
                    if (label) label.text = levelCatalog.Label(SceneManager.GetActiveScene().path);
            systemActions = inputActions.FindActionMap("System", true);
            pauseAction = systemActions.FindAction("Pause", true);
            cancelAction = inputActions.FindAction("UI/Cancel", true);
            Time.timeScale = 1;
            Application.targetFrameRate = 60;
            home.SetActive(true); hud.SetActive(false); result.SetActive(false);
            if (versionLabel)
            {
                versionLabel.text = "NEW VERSION  " + Application.version;
                versionLabel.gameObject.SetActive(VersionNotice.IsNew);
            }
            var selection = GetComponent<LevelSelection>();
            if (selection) startButton.onClick.AddListener(selection.PlaySelected);
            else startButton.onClick.AddListener(Begin);
            resultButton.onClick.AddListener(ResultAction);
            homeButton.onClick.AddListener(Restart);
            if (layeredButton)
            {
                standardHomeControls = homeControls.text;
                standardHomeSwitch = homeSwitch.text;
                layeredButton.onClick.AddListener(() => { LayeredSenses = !LayeredSenses; RefreshTestMode(); });
                RefreshTestMode();
            }
        }
        void OnEnable() { systemActions.Enable(); }
        void OnDisable() { systemActions.Disable(); }
        void Start()
        {
            if (requestedLevel == SceneManager.GetActiveScene().path)
            {
                requestedLevel = null; startAfterReload = false; Begin(); return;
            }
            if (!startAfterReload) return;
            startAfterReload = false;
            Begin();
        }
        public void Begin()
        {
            if (Playing) return;
            if (levelIntro && !levelIntro.Completed)
            {
                if (levelIntro.Visible) return;
                home.SetActive(false); hud.SetActive(false); result.SetActive(false);
                player.SetMouseAim(false);
                levelIntro.Show();
                return;
            }
            player.viewCamera.rect = new Rect(60f / 640f, 0, 580f / 640f, 1);
            if (versionLabel)
            {
                versionLabel.rectTransform.anchorMin = versionLabel.rectTransform.anchorMax = new Vector2(30f / 640f, 1);
                versionLabel.rectTransform.pivot = new Vector2(.5f, 1);
                versionLabel.rectTransform.anchoredPosition = new Vector2(0, -1048);
                versionLabel.rectTransform.sizeDelta = new Vector2(156, 30);
                versionLabel.fontSize = 16;
                versionLabel.text = "NEW " + Application.version;
                if (gameplayHud)
                {
                    versionLabel.rectTransform.anchorMin = versionLabel.rectTransform.anchorMax = new Vector2(1, 0);
                    versionLabel.rectTransform.pivot = new Vector2(1, 0);
                    versionLabel.rectTransform.anchoredPosition = new Vector2(-12, 12);
                    versionLabel.rectTransform.sizeDelta = new Vector2(300, 30);
                }
            }
            player.PrepareSenses();
            elapsedTime = 0;
            if (timerLabel) timerLabel.text = "TIME  00:00.0";
            home.SetActive(false); hud.SetActive(true); Playing = true;
            player.SetMouseAim(true);
            gameplayEnabledFrame = Time.frameCount;
            startTime = Time.time;
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
        void Update()
        {
            if (levelIntro && levelIntro.Visible)
            {
                if (cancelAction.WasPressedThisFrame()) Restart();
                return;
            }
            if (promptsGamepad != PlayerController.UsingGamepad && layeredButton) RefreshTestMode();
            if (!Playing && PlayerController.UsingGamepad && !UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(home.activeSelf ? startButton.gameObject : resultButton.gameObject);
            if (cancelAction.WasPressedThisFrame() && (finished || (home.activeSelf && SceneManager.GetActiveScene().path != LevelSelection.MenuPath)))
            {
                Restart();
                return;
            }
            if (!finished && !falling && !home.activeSelf && (pauseAction.WasPressedThisFrame() || (paused && cancelAction.WasPressedThisFrame())))
            {
                paused = !paused; Playing = !paused; player.SetMouseAim(Playing); Time.timeScale = paused ? 0 : 1;
                gameplayEnabledFrame = Time.frameCount;
                result.SetActive(paused);
                resultTitle.text = "SIGNAL PAUSED";
                resultBody.text = "Take a breath. The floor can wait.";
                resultButtonLabel.text = "RESUME";
                if (paused) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(resultButton.gameObject);
                else UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
            if (!Playing) return;
            elapsedTime += Time.deltaTime;
            if (!Playing) return;
            if (Time.unscaledTime < nextHud) return;
            nextHud = Time.unscaledTime + .1f;
            if (gameplayHud)
            {
                if (gameplayHud.timer) gameplayHud.timer.text = FormatTime(elapsedTime);
                return;
            }
            string[] modes = { "01  LIGHT", "03  SOUND", "02  SCENT" };
            status.text = modes[player.Sense] + "\n\nBOLTS " + player.BoltsRemaining + "\nVIAL " + (player.HasVial ? "1" : "0");
            batteryFill.fillAmount = player.Battery;
            if (timerLabel) timerLabel.text = "TIME\n" + FormatTime(elapsedTime);
            int percent = player.Recharging ? Mathf.FloorToInt(player.Battery * 100) : Mathf.CeilToInt(player.Battery * 100);
            batteryLabel.text = (player.Recharging ? "CHARGING\n" : "LIGHT\n") + percent + "%";
            string actionHint = PlayerController.UsingGamepad ? "RT/R2 or A/X" : "LMB";
            hint.text = player.BoltsRemaining == 0 ? "NO BOLTS\nWalk near a resting bolt to collect it." :
                Time.time - startTime < 12 ? "Collect resting bolts.\nAvoid holes." :
                player.Sense == 0 ? actionHint + "\nFLASHLIGHT\nWatch for holes." :
                player.Sense == 1 ? actionHint + "\nHOLD TO THROW\nRelease to launch." :
                actionHint + "\nDROP VIAL\nUse a spot the creature can reach.";
        }
        public void Finish(bool escaped)
        {
            if (!Playing) return;
            ShowResult(escaped, false);
        }
        void ShowResult(bool escaped, bool fell)
        {
            Playing = false; player.SetMouseAim(false); finished = true;
            won = escaped;
            nextLevel = escaped ? LevelSelection.NextLevel(SceneManager.GetActiveScene().path, levelCatalog) : null;
            result.SetActive(true);
            resultTitle.text = escaped ? "ONE FLOOR CLOSER." : fell ? "WATCH YOUR STEP." : "SIGNAL LOST.";
            resultBody.text = escaped ? (levelCatalog ? levelCatalog.Label(SceneManager.GetActiveScene().path) : SceneManager.GetActiveScene().name) + " cleared. You found the service stairs.\n" +
                (nextLevel != null ? "Continue to " + (levelCatalog ? levelCatalog.Label(nextLevel) : System.IO.Path.GetFileNameWithoutExtension(nextLevel)) + "." : "No further levels are available. Return to level selection.") :
                fell ? "You fell through the floor.\nUse the flashlight or send a bolt ahead before crossing." :
                "The creature reached you.\nTry throwing past it, then move while it investigates.";
            resultButtonLabel.text = escaped ? (nextLevel != null ? "NEXT LEVEL" : "LEVEL SELECT") : "TRY AGAIN";
            resultBody.text += "\nTIME  " + FormatTime(elapsedTime);
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(resultButton.gameObject);
        }
        public void FallIntoHole(FloorHole hole)
        {
            if (!Playing) return;
            Playing = false; player.SetMouseAim(false); falling = true;
            player.aimMarker.gameObject.SetActive(false);
            player.senses.PlayFallSound(player.transform.position, hole.fallSound);
            StartCoroutine(Fall(hole.fallDuration));
        }
        IEnumerator Fall(float duration)
        {
            Vector3 originalScale = player.transform.localScale;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                player.transform.localScale = originalScale * Mathf.Lerp(1, .03f, elapsed / duration);
                yield return null;
            }
            player.gameObject.SetActive(false);
            falling = false;
            ShowResult(false, true);
        }
        void ResultAction()
        {
            if (paused)
            {
                paused = false; Playing = true; player.SetMouseAim(true); Time.timeScale = 1; result.SetActive(false);
                gameplayEnabledFrame = Time.frameCount;
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
            else if (won)
            {
                if (nextLevel != null) PlayLevel(nextLevel);
                else Restart();
            }
            else
            {
                startAfterReload = true;
                Time.timeScale = 1;
                SceneManager.LoadScene(SceneManager.GetActiveScene().path);
            }
        }
        public static void PlayLevel(string scenePath)
        {
            requestedLevel = scenePath; startAfterReload = false; Time.timeScale = 1;
            SceneManager.LoadScene(scenePath);
        }
        public void Restart()
        {
            requestedLevel = null; startAfterReload = false; Time.timeScale = 1;
            SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(LevelSelection.MenuPath)
                ? LevelSelection.MenuPath : SceneManager.GetActiveScene().path);
        }
        void OnDestroy() { Time.timeScale = 1; }
        void OnApplicationFocus(bool focused)
        {
            if (!focused) PauseForInterruption("Select RESUME to return to the floor.");
        }
        public void PauseForInterruption(string message)
        {
            if (!Playing) return;
            paused = true; Playing = false; player.SetMouseAim(false); Time.timeScale = 0; result.SetActive(true);
            resultTitle.text = "SIGNAL PAUSED"; resultBody.text = message; resultButtonLabel.text = "RESUME";
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(resultButton.gameObject);
        }
    }
}
