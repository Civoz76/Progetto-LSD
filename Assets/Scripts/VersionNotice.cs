using System;
using UnityEngine;

namespace ProjectLSD
{
    public static class VersionNotice
    {
        const string Key = "ProjectLSD.LastSeenVersion";
        static bool checkedThisRun, isNew;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { checkedThisRun = false; isNew = false; }
        public static bool IsNew
        {
            get
            {
                if (checkedThisRun) return isNew;
                checkedThisRun = true;
                string current = Application.version;
                bool hasSaved = PlayerPrefs.HasKey(Key);
                string saved = PlayerPrefs.GetString(Key, "");
                isNew = !hasSaved || (TryVersion(current, out var now) && (!TryVersion(saved, out var before) || now.CompareTo(before) > 0));
                if (isNew) { PlayerPrefs.SetString(Key, current); PlayerPrefs.Save(); }
                return isNew;
            }
        }
        static bool TryVersion(string value, out Version result)
        {
            if (!Version.TryParse(value, out var parsed)) { result = null; return false; }
            result = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build), Math.Max(0, parsed.Revision));
            return true;
        }
    }
}
