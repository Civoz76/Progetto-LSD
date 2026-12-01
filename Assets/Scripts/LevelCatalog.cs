using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLSD
{
    public sealed class LevelCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
#if UNITY_EDITOR
            public UnityEditor.SceneAsset scene;
#endif
            [HideInInspector] public string scenePath;
            public bool enabled = true;
            public string displayName;
            public string description;
        }
        [Tooltip("Order controls both the selector and NEXT LEVEL.")]
        public List<Entry> levels = new List<Entry>();
        public static LevelCatalog Default => Resources.Load<LevelCatalog>("LevelCatalog");
        public Entry Find(string path) => levels.Find(e => e != null && e.scenePath == path);
        public string Label(string path, string separator = " / ")
        {
            var entry = Find(path);
            if (entry == null || string.IsNullOrWhiteSpace(entry.displayName))
                return System.IO.Path.GetFileNameWithoutExtension(path);
            return string.IsNullOrWhiteSpace(entry.description)
                ? entry.displayName.Trim()
                : entry.displayName.Trim() + separator + entry.description.Trim();
        }
#if UNITY_EDITOR
        public void RefreshPaths()
        {
            foreach (var entry in levels)
                if (entry != null) entry.scenePath = entry.scene ? UnityEditor.AssetDatabase.GetAssetPath(entry.scene) : "";
        }
        void OnValidate() { RefreshPaths(); }
#endif
    }
}
