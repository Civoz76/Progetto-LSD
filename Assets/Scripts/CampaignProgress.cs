using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLSD
{
    public sealed class CampaignProgress
    {
        const string SaveKey = "ProjectLSD.CampaignProgress";

        [Serializable]
        sealed class Save
        {
            public string version;
            public float totalSeconds = -1;
        }

        readonly HashSet<string> playableLevels;
        readonly HashSet<string> clearedThisRun = new HashSet<string>();
        readonly Save save;

        public int RetriesRemaining { get; private set; }

        public CampaignProgress(LevelCatalog catalog)
        {
            playableLevels = new HashSet<string>(LevelSelection.GetPlayableLevels(catalog));
            save = Load();
            if (save.version != Application.version)
            {
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
                save = new Save { version = Application.version };
            }

        }

        public void ResetRun()
        {
            clearedThisRun.Clear();
            RetriesRemaining = 0;
        }

        public bool TrySpendRetry()
        {
            if (RetriesRemaining == 0) return false;
            RetriesRemaining--;
            return true;
        }

        public bool RecordClear(string scenePath, float seconds, out float? completedTime)
        {
            completedTime = null;
            if (!playableLevels.Contains(scenePath) || seconds < 0 || float.IsNaN(seconds) ||
                float.IsInfinity(seconds) || !clearedThisRun.Add(scenePath))
                return false;

            RetriesRemaining++;
            if (clearedThisRun.Count != playableLevels.Count) return false;

            completedTime = seconds;
            if (save.totalSeconds >= 0 && seconds >= save.totalSeconds) return false;
            save.totalSeconds = seconds;
            Persist();
            return true;
        }

        public bool TryGetCompletionTime(out float totalSeconds)
        {
            totalSeconds = Mathf.Max(0, save.totalSeconds);
            return save.totalSeconds >= 0;
        }

        static Save Load()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) return new Save { version = Application.version };
            try { return JsonUtility.FromJson<Save>(json) ?? new Save(); }
            catch (ArgumentException) { return new Save(); }
        }

        void Persist()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));
            PlayerPrefs.Save();
        }
    }
}
