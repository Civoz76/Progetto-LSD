using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using System.Collections;

namespace ProjectLSD
{
    [DefaultExecutionOrder(-9000)]
    public sealed class SessionController : MonoBehaviour
    {
        public const string CommonPath = "Assets/Scenes/Common.unity";
        public static SessionController Instance { get; private set; }
        public LevelContext CurrentLevel { get; private set; }
        public string CurrentLevelPath => CurrentLevel ? CurrentLevel.gameObject.scene.path : CommonPath;
        public bool Transitioning { get; private set; }
        public CampaignProgress Progress { get; private set; }
        public SenseWheel senseWheel;
        public Camera menuCamera;
        [Header("Input")]
        public InputActionAsset inputActions;
        [SerializeField] Texture2D menuCursor;
        [SerializeField] RawImage menuCursorImage;
        [SerializeField, Range(.25f, 2f)] float menuCursorScale = .67f;
        Canvas menuCursorCanvas;
#if UNITY_WEBGL && !UNITY_EDITOR
        bool waitingForFirstWebClick = true;
        Vector2? webCursorPreview;

        // Called by the WebGL template while the canvas may still lack input focus.
        public void PreviewWebCursor(string position)
        {
            if (position == "clicked")
            {
                waitingForFirstWebClick = false;
                webCursorPreview = null;
                return;
            }

            webCursorPreview = null;
            if (!waitingForFirstWebClick || string.IsNullOrEmpty(position)) return;
            int separator = position.IndexOf(',');
            if (separator < 0) return;
            var style = System.Globalization.NumberStyles.Float;
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            if (float.TryParse(position.Substring(0, separator), style, culture, out float x) &&
                float.TryParse(position.Substring(separator + 1), style, culture, out float y))
                webCursorPreview = new Vector2(x, y);
        }
#endif
        bool waitingForPauseMouse;
        Vector2 pauseMousePosition;
        [Header("Scene references")]
        public GameObject home, hud, result;
        [SerializeField] GameObject pauseBackdrop, gameOverBackdrop, levelClearedBackdrop, campaignClearedBackdrop;
        public LevelIntro levelIntro;
        public CameraShake cameraShake;
        public GameplayHud gameplayHud;
        public TMP_Text resultTitle, resultBody, resultButtonLabel, status, batteryLabel, hint;
        public TMP_Text timerLabel, versionLabel;
        [SerializeField] TMP_Text homeRecordLabel;
        public LevelCatalog levelCatalog;
        [SerializeField] TMP_Text resultLevelLabel;
        public static bool LayeredSenses { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTestMode() { LayeredSenses = false; Instance = null; }
        public Button layeredButton;
        [SerializeField] bool allowLayeredSensesTest;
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
                controlsLabel.text = "LS MOVE\nRS AIM\nLT/RT ACTION\nL2/R2 ACTION\nLB/RB SENSE\nL1/R1 SENSE\n" + (LayeredSenses ? "Y/TRIANGLE LIGHT\n" : "HOLD: WHEEL\n") + "START PAUSE";
                homeControls.text = "Left stick moves. Right stick aims. Use LT or RT (L2 or R2) for the active sense.";
                homeSwitch.text = LayeredSenses
                    ? "LB or RB (L1 or R1) changes sense. Y / Triangle toggles the flashlight."
                    : "Tap LB or RB (L1 or R1) to cycle senses. Hold, choose with right stick, then release.";
            }
        }
        public Button startButton, resultButton, homeButton;
        [SerializeField] GameObject controlsScreen;
        [SerializeField] Button openControlsButton, closeControlsButton, pauseControlsButton;
        [SerializeField] AudioSource buttonClickAudio;
        public AtmosphereAudio atmosphereAudio;

        void PlayButtonClick()
        {
            buttonClickAudio.PlayOneShot(buttonClickAudio.clip);
        }
        public Image batteryFill;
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
        bool won, retryAvailable;
        string nextLevel;
        float startTime, nextHud;
        float elapsedTime;
        Vector2 versionAnchorMin, versionAnchorMax, versionPivot, versionPosition, versionSize;
        Vector4 resultBodyMargin;
        float versionFontSize;
        string RetryCountLabel => "RETRIES LEFT  " + Progress.RetriesRemaining;
        static string FormatTime(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00") + "." + Mathf.FloorToInt((seconds - total) * 10);
        }
        void Awake()
        {
            if (menuCursorImage) menuCursorCanvas = menuCursorImage.GetComponentInParent<Canvas>();
            Instance = this;
            if (!levelCatalog) levelCatalog = LevelCatalog.Default;
#if UNITY_EDITOR
            if (levelCatalog) levelCatalog.RefreshPaths();
#endif
            Progress = new CampaignProgress(levelCatalog);
            if (!homeRecordLabel)
                foreach (var label in home.GetComponentsInChildren<TMP_Text>(true))
                    if (label.name == "Record") { homeRecordLabel = label; break; }
            if (homeRecordLabel) homeRecordLabel.text = string.Empty;
            RefreshHomeRecord();
            systemActions = inputActions.FindActionMap("System", true);
            pauseAction = systemActions.FindAction("Pause", true);
            cancelAction = inputActions.FindAction("UI/Cancel", true);
            Time.timeScale = 1;
            Application.targetFrameRate = 60;
            home.SetActive(true); hud.SetActive(false); result.SetActive(false);
            resultBodyMargin = resultBody.margin;
            if (versionLabel)
            {
                var rect = versionLabel.rectTransform;
                versionAnchorMin = rect.anchorMin; versionAnchorMax = rect.anchorMax;
                versionPivot = rect.pivot; versionPosition = rect.anchoredPosition; versionSize = rect.sizeDelta;
                versionFontSize = versionLabel.fontSize;
                versionLabel.text = "NEW VERSION  " + Application.version;
                versionLabel.gameObject.SetActive(VersionNotice.IsNew);
            }
            if (buttonClickAudio && buttonClickAudio.clip)
                foreach (var root in gameObject.scene.GetRootGameObjects())
                    foreach (var button in root.GetComponentsInChildren<Button>(true))
                        button.onClick.AddListener(PlayButtonClick);

            var selection = GetComponent<LevelSelection>();
            if (controlsScreen && openControlsButton && closeControlsButton)
            {
                controlsScreen.SetActive(false);
                openControlsButton.onClick.AddListener(OpenControls);
                closeControlsButton.onClick.AddListener(CloseControls);
                if (pauseControlsButton) pauseControlsButton.onClick.AddListener(OpenControls);
            }
            if (selection) startButton.onClick.AddListener(selection.PlaySelected);
            else startButton.onClick.AddListener(Begin);
            resultButton.onClick.AddListener(ResultAction);
            homeButton.onClick.AddListener(Restart);
            if (layeredButton)
            {
                standardHomeControls = homeControls.text;
                standardHomeSwitch = homeSwitch.text;
                layeredButton.gameObject.SetActive(allowLayeredSensesTest);
                if (allowLayeredSensesTest)
                    layeredButton.onClick.AddListener(() => { LayeredSenses = !LayeredSenses; RefreshTestMode(); });
                RefreshTestMode();
            }
        }
        void OnEnable()
        {
            systemActions.Enable();
            foreach (var map in inputActions.actionMaps) map.actionTriggered += TrackMenuInput;
        }
        void OnDisable()
        {
            foreach (var map in inputActions.actionMaps) map.actionTriggered -= TrackMenuInput;
            systemActions.Disable();
        }
        void TrackMenuInput(InputAction.CallbackContext context)
        {
            if (!player || !player.isActiveAndEnabled) PlayerController.TrackMenuDevice(context);
        }
        public void Begin()
        {
            if (Playing || Transitioning || !CurrentLevel) return;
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
            if (gameplayHud && gameplayHud.timer) gameplayHud.timer.text = FormatTime(elapsedTime);
            if (timerLabel) timerLabel.text = "TIME  " + FormatTime(elapsedTime);
            home.SetActive(false); hud.SetActive(true); Playing = true;
            player.SetMouseAim(true);
            gameplayEnabledFrame = Time.frameCount;
            startTime = Time.time;
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
        void Update()
        {
            if (Transitioning) return;
            if (controlsScreen && controlsScreen.activeInHierarchy)
            {
                if (cancelAction.WasPressedThisFrame()) CloseControls();
                return;
            }
            if (levelIntro && levelIntro.Visible)
            {
                if (cancelAction.WasPressedThisFrame()) Restart();
                return;
            }
            if (promptsGamepad != PlayerController.UsingGamepad && layeredButton) RefreshTestMode();
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            var selected = eventSystem.currentSelectedGameObject;
            bool nextLevelVisible = finished && won && nextLevel != null && result.activeInHierarchy;
            if (!Playing && (!selected || !selected.activeInHierarchy) && (PlayerController.UsingGamepad || nextLevelVisible))
                eventSystem.SetSelectedGameObject(home.activeSelf
                    ? startButton.gameObject
                    : (resultButton.IsActive() && resultButton.IsInteractable() ? resultButton : homeButton).gameObject);
            if (cancelAction.WasPressedThisFrame() && (finished || (home.activeSelf && CurrentLevelPath != LevelSelection.MenuPath)))
            {
                Restart();
                return;
            }
            if (CurrentLevel && !finished && !falling && !home.activeSelf && (pauseAction.WasPressedThisFrame() || (paused && cancelAction.WasPressedThisFrame())))
            {
                paused = !paused; Playing = !paused; player.SetMouseAim(Playing); Time.timeScale = paused ? 0 : 1;
                if (paused) WaitForPauseMouse();
                gameplayEnabledFrame = Time.frameCount;
                if (paused) resultButton.gameObject.SetActive(true);
                if (paused) ShowResultPanel(pauseBackdrop);
                else result.SetActive(false);
                resultTitle.text = "SIGNAL PAUSED";
                resultBody.text = "Take a breath. The floor can wait.\n" + RetryCountLabel;
                resultButtonLabel.text = "RESUME";
                if (paused) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(resultButton.gameObject);
                else UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
            if (!Playing) return;
            elapsedTime += Time.deltaTime;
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
            string actionHint = PlayerController.UsingGamepad ? "LT / RT" : "LMB";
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
            // Reserve the retry on death, even when it was the last one in the run.
            retryAvailable = !escaped && Progress.TrySpendRetry();
            if (escaped)
            {
                if (Progress.RecordClear(CurrentLevelPath, elapsedTime, out float? completedTime))
                    RefreshHomeRecord();
                if (completedTime.HasValue)
                {
                    nextLevel = null;
                    ShowCampaignEnding(FormatTime(completedTime.Value));
                    if (atmosphereAudio) atmosphereAudio.PlayVictoryMusic();
                    return;
                }
            }
            nextLevel = escaped ? LevelSelection.NextLevel(CurrentLevelPath, levelCatalog) : null;
            if (!escaped && atmosphereAudio) atmosphereAudio.PlayGameOver();
            bool canUseResultAction = escaped || retryAvailable;
            resultButton.interactable = canUseResultAction;
            resultButton.gameObject.SetActive(true);
            ShowResultPanel(escaped ? levelClearedBackdrop : gameOverBackdrop);
            resultTitle.text = escaped ? "ONE FLOOR CLOSER." : fell ? "WATCH YOUR STEP." : "SIGNAL LOST.";
            resultBody.text = escaped ? (levelCatalog ? levelCatalog.Label(CurrentLevelPath) : System.IO.Path.GetFileNameWithoutExtension(CurrentLevelPath)) + " cleared. You found the service stairs.\n" +
                (nextLevel != null ? "Continue to " + (levelCatalog ? levelCatalog.Label(nextLevel) : System.IO.Path.GetFileNameWithoutExtension(nextLevel)) + "." : "There are still many levels to go...\n\nTHAT'S ALL FOR NOW\nSTAY TUNED FOR THE REMAINING LEVELS!") :
                fell ? "You fell through the floor.\nUse the flashlight or send a bolt ahead before crossing." :
                "The creature reached you.\nTry throwing past it, then move while it investigates.";
            // Count the retry reserved for this death alongside those still in reserve.
            string retryLabel = retryAvailable ? $"RETRY ({Progress.RetriesRemaining + 1})" : "RETRY (0)";
            resultButtonLabel.text = escaped ? (nextLevel != null ? "NEXT LEVEL" : "LEVEL SELECT") : retryLabel;
            resultBody.text += "\n" + (escaped ? RetryCountLabel : retryLabel);
            resultBody.text += "\nTIME  " + FormatTime(elapsedTime);
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(
                (canUseResultAction ? resultButton : homeButton).gameObject);
        }
        public void FallIntoHole(FloorHole hole)
        {
            if (!Playing) return;
            Playing = false; player.SetMouseAim(false); falling = true;
            player.senses.PlayFallSound(player.transform.position, hole.fallSound);
            StartCoroutine(Fall(hole.fallDuration));
        }

        void ShowCampaignEnding(string time)
        {
            resultButton.gameObject.SetActive(false);
            ShowResultPanel(campaignClearedBackdrop ? campaignClearedBackdrop : levelClearedBackdrop);
            resultTitle.text = "THAT'S ALL FOR NOW";
            resultBody.text = "There are still many levels to go...\n\nSTAY TUNED FOR THE REMAINING LEVELS!\n\nTOTAL TIME  " + time;
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(homeButton.gameObject);
        }

#if UNITY_EDITOR
        [ContextMenu("Preview Final Screen", true)]
        bool CanPreviewFinalScreen() => Application.isPlaying && !Transitioning && home && home.activeInHierarchy;

        [ContextMenu("Preview Final Screen")]
        void PreviewFinalScreen()
        {
            if (!CanPreviewFinalScreen()) return;
            var levels = LevelSelection.GetPlayableLevels(levelCatalog);
            if (levels.Count > 0) RefreshResultLevelLabel(levels[levels.Count - 1]);
            home.SetActive(false);
            finished = true;
            ShowCampaignEnding(Progress.TryGetCompletionTime(out float bestTime) ? FormatTime(bestTime) : "--:--.-");
        }
#endif

        void ShowResultPanel(GameObject backdrop)
        {
            if (pauseBackdrop) pauseBackdrop.SetActive(backdrop == pauseBackdrop);
            if (gameOverBackdrop) gameOverBackdrop.SetActive(backdrop == gameOverBackdrop);
            if (levelClearedBackdrop) levelClearedBackdrop.SetActive(backdrop == levelClearedBackdrop);
            if (campaignClearedBackdrop) campaignClearedBackdrop.SetActive(backdrop == campaignClearedBackdrop);
            // Keep the pause message clear of the right-hand button column.
            resultBody.margin = pauseControlsButton && backdrop == pauseBackdrop
                ? resultBodyMargin + new Vector4(200f, 0f, 200f, 0f)
                : resultBodyMargin;
            result.SetActive(true);
        }

        void RefreshHomeRecord()
        {
            if (homeRecordLabel && Progress.TryGetCompletionTime(out float seconds))
                homeRecordLabel.text = FormatTime(seconds);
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
            if (Transitioning) return;
            if (paused)
            {
                paused = false; Playing = true; player.SetMouseAim(true); Time.timeScale = 1; result.SetActive(false);
                gameplayEnabledFrame = Time.frameCount;
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
            else if (won)
            {
                if (nextLevel != null) StartCoroutine(ChangeLevel(nextLevel, continueRun: true));
                else Restart();
            }
            else if (finished && retryAvailable)
            {
                StartCoroutine(ChangeLevel(CurrentLevelPath, continueRun: true));
            }
        }
        public static void PlayLevel(string scenePath)
        {
            if (Instance && !Instance.Transitioning) Instance.StartCoroutine(Instance.ChangeLevel(scenePath));
        }
        public void Restart()
        {
            if (!Transitioning) StartCoroutine(ChangeLevel(null));
        }
        public void EnterAuthoredLevel(LevelContext level)
        {
            if (CurrentLevel || Transitioning) return;
            StartCoroutine(EnterDirect(level));
        }
        IEnumerator EnterDirect(LevelContext level)
        {
            Transitioning = true;
            ResetRun();
            AttachLevel(level);
            yield return null; // Awake/Start of the newly activated world run before gameplay.
            Transitioning = false;
            Begin();
        }
        void AttachLevel(LevelContext level)
        {
            CurrentLevel = level;
            player = level.player; exit = level.exit; cameraShake = level.cameraShake;
            paused = finished = falling = won = false;
            retryAvailable = false;
            resultButton.interactable = true;
            nextHud = 0;
            nextLevel = null;
            Time.timeScale = 1;
            SceneManager.SetActiveScene(level.gameObject.scene);
            level.Connect(this);
            gameplayHud.player = player;
            levelIntro.Configure(level);
            RefreshResultLevelLabel(CurrentLevelPath);
            home.SetActive(false); hud.SetActive(false); result.SetActive(false);
            if (menuCamera) menuCamera.gameObject.SetActive(false);
            level.ActivateWorld();
            player.SetMouseAim(false);
        }
        void RefreshResultLevelLabel(string scenePath)
        {
            if (!resultLevelLabel) return;
            string floorName = levelCatalog ? levelCatalog.Label(scenePath, "\n") : System.IO.Path.GetFileNameWithoutExtension(scenePath);
            resultLevelLabel.text = "PROJECT LSD  /  " + floorName.ToUpperInvariant();
        }

        void ResetRun()
        {
            elapsedTime = 0;
            retryAvailable = false;
            Progress.ResetRun();
        }

        IEnumerator ChangeLevel(string path, bool continueRun = false)
        {
            if (!string.IsNullOrEmpty(path) && !Application.CanStreamedLevelBeLoaded(path))
            {
                Debug.LogError("Level is not enabled in Build Settings: " + path);
                yield break;
            }
            if (!continueRun) ResetRun();
            if (!string.IsNullOrEmpty(path) && atmosphereAudio) atmosphereAudio.RestoreMenuMusic();
            Transitioning = true;
            Playing = false;
            Time.timeScale = 1;
            if (player) player.SetMouseAim(false);
            if (cameraShake) cameraShake.StopShake();
            home.SetActive(false); hud.SetActive(false); result.SetActive(false);
            levelIntro.gameObject.SetActive(false);
            senseWheel.gameObject.SetActive(false);
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            var old = CurrentLevel;
            if (old && old.player && old.player.viewCamera) old.player.viewCamera.gameObject.SetActive(false);
            CurrentLevel = null;
            gameplayHud.player = null;
            player = null; exit = null; cameraShake = null;
            SceneManager.SetActiveScene(gameObject.scene);
            if (menuCamera) menuCamera.gameObject.SetActive(true);
            if (old) yield return SceneManager.UnloadSceneAsync(old.gameObject.scene);
            if (!string.IsNullOrEmpty(path))
            {
                yield return SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
                var loaded = SceneManager.GetSceneByPath(path);
                LevelContext context = null;
                foreach (var root in loaded.GetRootGameObjects())
                    if (root.TryGetComponent<LevelContext>(out var candidate)) { context = candidate; break; }
                if (context)
                {
                    AttachLevel(context);
                    yield return null;
                    Transitioning = false;
                    Begin();
                    yield break;
                }
                Debug.LogError("Missing LevelContext in " + path);
                yield return SceneManager.UnloadSceneAsync(loaded);
            }
            paused = finished = falling = won = false;
            Time.timeScale = 1;
            home.SetActive(true);
            if (versionLabel)
            {
                var rect = versionLabel.rectTransform;
                rect.anchorMin = versionAnchorMin; rect.anchorMax = versionAnchorMax;
                rect.pivot = versionPivot; rect.anchoredPosition = versionPosition; rect.sizeDelta = versionSize;
                versionLabel.fontSize = versionFontSize;
                versionLabel.text = "NEW VERSION  " + Application.version;
                versionLabel.gameObject.SetActive(VersionNotice.IsNew);
            }
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(startButton.gameObject);
            Transitioning = false;
        }
        void OpenControls()
        {
            (paused ? result : home).SetActive(false);
            controlsScreen.SetActive(true);
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(closeControlsButton.gameObject);
        }

        void CloseControls()
        {
            controlsScreen.SetActive(false);
            (paused ? result : home).SetActive(true);
            var returnButton = paused ? pauseControlsButton : openControlsButton;
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(returnButton.gameObject);
        }

        void LateUpdate()
        {
            if (!menuCursorImage || !menuCursor || !menuCursorCanvas) return;
            bool inHomeMenu = home.activeInHierarchy || (controlsScreen && controlsScreen.activeInHierarchy);
            bool inMenu = inHomeMenu || result.activeInHierarchy || (levelIntro && levelIntro.Visible);
            // Pause can open while the browser is still releasing pointer lock.
            if (inMenu && Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;

            if (!inMenu)
            {
                menuCursorImage.enabled = false;
                return;
            }

            Vector2 mousePosition;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (inHomeMenu && waitingForFirstWebClick)
            {
                if (!webCursorPreview.HasValue)
                {
                    menuCursorImage.enabled = false;
                    return;
                }
                Rect area = menuCursorCanvas.pixelRect;
                Vector2 preview = webCursorPreview.Value;
                mousePosition = new Vector2(area.x + preview.x * area.width, area.y + preview.y * area.height);
            }
            else
#endif
            {
                var mouse = Mouse.current;
                if (mouse == null || !Application.isFocused)
                {
                    menuCursorImage.enabled = false;
                    return;
                }
                mousePosition = mouse.position.ReadValue();
            }

            if (paused && waitingForPauseMouse)
            {
                // Ignore the first sample after unlock, which can be a browser cursor warp.
                if (Time.frameCount == gameplayEnabledFrame || (mousePosition - pauseMousePosition).sqrMagnitude < 1f)
                {
                    menuCursorImage.enabled = false;
                    return;
                }
                waitingForPauseMouse = false;
            }
            var rect = menuCursorImage.rectTransform;
            if (!menuCursorCanvas.pixelRect.Contains(mousePosition))
            {
                menuCursorImage.enabled = false;
                return;
            }
            mousePosition.x = Mathf.Round(mousePosition.x);
            mousePosition.y = Mathf.Round(mousePosition.y);
            menuCursorImage.enabled = RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)rect.parent, mousePosition, null, out var localPoint);
            if (!menuCursorImage.enabled) return;

            rect.localPosition = localPoint;
            rect.sizeDelta = new Vector2(menuCursor.width, menuCursor.height) *
                (menuCursorScale / menuCursorCanvas.scaleFactor);
            menuCursorImage.texture = menuCursor;
        }

        void WaitForPauseMouse()
        {
            var mouse = Mouse.current;
            waitingForPauseMouse = mouse != null;
            if (mouse != null) pauseMousePosition = mouse.position.ReadValue();
            if (menuCursorImage) menuCursorImage.enabled = false;
        }

        void OnDestroy()
        {
            if (menuCursorImage) Cursor.visible = true;
            if (Instance == this) Instance = null;
            Time.timeScale = 1;
        }
        void OnApplicationFocus(bool focused)
        {
            if (!focused) PauseForInterruption("Select RESUME to return to the floor.");
        }
        public void PauseForInterruption(string message)
        {
            if (!Playing) return;
            paused = true; Playing = false; player.SetMouseAim(false); Time.timeScale = 0;
            resultButton.gameObject.SetActive(true);
            ShowResultPanel(pauseBackdrop);
            gameplayEnabledFrame = Time.frameCount;
            WaitForPauseMouse();
            resultTitle.text = "SIGNAL PAUSED";
            resultBody.text = message + "\n" + RetryCountLabel;
            resultButtonLabel.text = "RESUME";
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(resultButton.gameObject);
        }
    }
}
