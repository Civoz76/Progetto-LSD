using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ProjectLSD
{
    public sealed class LevelIntro : MonoBehaviour
    {
        [System.Serializable]
        public sealed class StoryPage
        {
            public string title;
            [TextArea(3, 12)] public string text;
            public Sprite image;
        }
        [Header("Opening story (before Floor 100)")]
        public StoryPage[] openingStory = new StoryPage[0];
        static bool storySeen;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStory() { storySeen = false; }
        public static void NewGame() { storySeen = false; }
        [TextArea(3, 12)] public string message = "Find the stairs. Keep moving. Stay alive.";
        [Min(1)] public float charactersPerSecond = 30;
        public TMP_Text title, body, buttonLabel;
        public Image illustration;
        public Button continueButton, backButton;
        public SessionController session;
        public bool Completed { get; private set; }
        public bool Visible => gameObject.activeInHierarchy;
        float visibleCharacters;
        bool initialized;
        int openedFrame;
        int storyIndex = -1;
        Sprite levelImage;
        string ContinueLabel => storyIndex >= 0 ? "CONTINUE" : "ENTER FLOOR";
        public void Configure(LevelContext level)
        {
            Completed = false;
            storyIndex = -1;
            message = level.introMessage;
            levelImage = level.introImage;
            charactersPerSecond = level.charactersPerSecond;
            gameObject.SetActive(false);
        }
        public void Show()
        {
            if (!initialized)
            {
                continueButton.onClick.AddListener(Advance);
                backButton.onClick.AddListener(session.Restart);
                initialized = true;
            }
            gameObject.SetActive(true);
            // Generated scenes inherit the template UI but not the opening narrative.
            storyIndex = !storySeen && System.IO.Path.GetFileNameWithoutExtension(session.CurrentLevelPath) == "Floor100" && openingStory.Length > 0 ? 0 : -1;
            ShowPage();
        }
        void ShowPage()
        {
            if (session.cameraShake)
            {
                session.cameraShake.StopShake();
                if (storyIndex == 1) session.cameraShake.PlayIntro();
            }
            openedFrame = Time.frameCount;
            title.text = storyIndex >= 0 ? openingStory[storyIndex].title :
                session.levelCatalog ? session.levelCatalog.Label(session.CurrentLevelPath, "\n") : System.IO.Path.GetFileNameWithoutExtension(session.CurrentLevelPath);
            body.text = storyIndex >= 0 ? openingStory[storyIndex].text : message;
            illustration.sprite = storyIndex >= 0 ? openingStory[storyIndex].image : levelImage;
            body.maxVisibleCharacters = int.MaxValue;
            body.ForceMeshUpdate();
            visibleCharacters = 0;
            body.maxVisibleCharacters = 0;
            illustration.enabled = illustration.sprite != null;
            buttonLabel.text = "SHOW TEXT";
            SelectContinue();
        }
        void Update()
        {
            visibleCharacters += Time.unscaledDeltaTime * Mathf.Max(1, charactersPerSecond);
            body.maxVisibleCharacters = Mathf.Min(body.textInfo.characterCount, Mathf.FloorToInt(visibleCharacters));
            if (body.maxVisibleCharacters >= body.textInfo.characterCount) buttonLabel.text = ContinueLabel;
            if (PlayerController.UsingGamepad && EventSystem.current && !EventSystem.current.currentSelectedGameObject)
                SelectContinue();
        }
        void SelectContinue()
        {
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
        }
        public void Advance()
        {
            if (Time.frameCount == openedFrame) return;
            if (body.maxVisibleCharacters < body.textInfo.characterCount)
            {
                visibleCharacters = body.textInfo.characterCount;
                body.maxVisibleCharacters = body.textInfo.characterCount;
                buttonLabel.text = ContinueLabel;
                return;
            }
            if (storyIndex >= 0)
            {
                storyIndex++;
                if (storyIndex >= openingStory.Length)
                {
                    storySeen = true;
                    storyIndex = -1;
                }
                ShowPage();
                return;
            }
            Completed = true;
            if (session.cameraShake) session.cameraShake.StopShake();
            gameObject.SetActive(false);
            session.Begin();
        }
    }
}
