using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLSD
{
    public sealed class CampaignProgress
    {
        const string SaveKey = "ProjectLSD.CampaignProgress";

        [Serializable]
        sealed class Clear
        {
            public string scenePath;
            public float seconds;
        }

        [Serializable]
        sealed class Save
        {
            public string version;
            public List<Clear> clears = new List<Clear>();
            public float totalSeconds = -1;
        }

        readonly List<string> playableLevels;
        readonly Save save;

        public CampaignProgress(LevelCatalog catalog)
        {
            playableLevels = LevelSelection.GetPlayableLevels(catalog);
            save = Load();
            if (save.version != Application.version || save.clears == null)
            {
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
                save = new Save { version = Application.version };
            }

            // Older saves retain the completed set along with its total.
            if (TrySumClears(out float total))
            {
                FinishRound(total);
                Persist();
            }
        }

        public bool RecordClear(string scenePath, float seconds)
        {
            if (!playableLevels.Contains(scenePath) || seconds < 0 || float.IsNaN(seconds) ||
                float.IsInfinity(seconds) || save.clears.Exists(clear => clear != null && clear.scenePath == scenePath))
                return false;

            save.clears.Add(new Clear { scenePath = scenePath, seconds = seconds });
            bool newRecord = TrySumClears(out float total) && FinishRound(total);
            Persist();
            return newRecord;
        }

        public bool TryGetCompletionTime(out float totalSeconds)
        {
            totalSeconds = Mathf.Max(0, save.totalSeconds);
            return save.totalSeconds >= 0;
        }

        bool TrySumClears(out float total)
        {
            total = 0;
            if (playableLevels.Count == 0) return false;
            foreach (string path in playableLevels)
            {
                var clear = save.clears.Find(entry => entry != null && entry.scenePath == path);
                if (clear == null) return false;
                total += clear.seconds;
            }
            return !float.IsInfinity(total) && !float.IsNaN(total);
        }

        bool FinishRound(float total)
        {
            save.clears.Clear();
            if (save.totalSeconds >= 0 && total >= save.totalSeconds) return false;
            save.totalSeconds = total;
            return true;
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
