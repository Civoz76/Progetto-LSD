using UnityEditor;
using UnityEngine;

public static class VersionNoticeTools
{
    [MenuItem("Project LSD/Reset New Version Notice")]
    public static void ResetNotice()
    {
        PlayerPrefs.DeleteKey("ProjectLSD.LastSeenVersion");
        PlayerPrefs.Save();
        Debug.Log("Version notice reset for the Editor. Enter Play Mode to see NEW VERSION again. Other preferences were preserved.");
    }
    [MenuItem("Project LSD/Reset New Version Notice", true)]
    static bool CanReset() => !EditorApplication.isPlayingOrWillChangePlaymode;
}
