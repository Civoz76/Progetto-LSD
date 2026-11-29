using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectLSD
{
    // All UI objects are authored in LevelSelect.unity; only text and listeners change at runtime.
    public sealed class LevelSelection : MonoBehaviour
    {
        public const string MenuPath = "Assets/Scenes/LevelSelect.unity";
        public Button previousButton, nextButton;
        public TMP_Text selectedLevel, description;
        public LevelCatalog catalog;
        readonly List<string> paths = new List<string>();
        static string lastSelection;
        int index;
        void Start()
        {
            if (!catalog) catalog = LevelCatalog.Default;
            paths.AddRange(GetPlayableLevels(catalog));
            int previous = paths.IndexOf(lastSelection);
            if (previous >= 0) index = previous;
            previousButton.onClick.AddListener(() => Change(-1));
            nextButton.onClick.AddListener(() => Change(1));
            Refresh();
        }
        public static List<string> GetPlayableLevels(LevelCatalog catalog = null)
        {
            var levels = new List<string>();
            if (!catalog) catalog = LevelCatalog.Default;
            if (!catalog) return levels;
#if UNITY_EDITOR
            catalog.RefreshPaths();
#endif
            var seen = new HashSet<string>();
            foreach (var entry in catalog.levels)
            {
                if (entry == null || !entry.enabled) continue;
                string path = entry.scenePath;
                if (string.IsNullOrEmpty(path) || path == MenuPath || !seen.Add(path)) continue;
#if UNITY_EDITOR
                if (!UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(path)) continue;
#endif
                if (!Application.CanStreamedLevelBeLoaded(path)) continue;
                levels.Add(path);
            }
            return levels;
        }
        public static string NextLevel(string currentPath, LevelCatalog catalog = null)
        {
            var levels = GetPlayableLevels(catalog);
            int current = levels.IndexOf(currentPath);
            return current >= 0 && current + 1 < levels.Count ? levels[current + 1] : null;
        }
        void Change(int direction)
        {
            if (paths.Count == 0) return;
            index = (index + direction + paths.Count) % paths.Count;
            Refresh();
        }
        void Refresh()
        {
            previousButton.interactable = nextButton.interactable = paths.Count > 1;
            GetComponent<SessionController>().startButton.interactable = paths.Count > 0;
            selectedLevel.text = paths.Count == 0 ? "NO LEVELS AVAILABLE" :
                catalog.Label(paths[index]);
            description.text = paths.Count == 0 ? "Add an enabled scene to the level catalog." :
                (index + 1) + " / " + paths.Count;
        }
        public void PlaySelected()
        {
            if (paths.Count == 0) return;
            lastSelection = paths[index];
            if (System.IO.Path.GetFileNameWithoutExtension(lastSelection) == "Floor100") LevelIntro.NewGame();
            SessionController.PlayLevel(lastSelection);
        }
    }
}
