using System.Linq;
using UnityEditor;
using ProjectLSD;

[CustomEditor(typeof(LevelCatalog))]
public sealed class LevelCatalogEditor : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("Drag scenes into entries. Names and descriptions are used throughout the game. Drag entries to reorder progression. Disabled or missing scenes are skipped.", MessageType.Info);
        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();
        if (EditorGUI.EndChangeCheck())
        {
            var catalog = (LevelCatalog)target;
            catalog.RefreshPaths();
            EditorUtility.SetDirty(catalog);
            SyncBuildScenes(catalog);
        }
    }
    public static void SyncBuildScenes(LevelCatalog catalog)
    {
        catalog.RefreshPaths();
        var paths = catalog.levels.Where(e => e != null && e.enabled && !string.IsNullOrEmpty(e.scenePath) && e.scenePath != LevelSelection.MenuPath)
            .Select(e => e.scenePath).Distinct().ToList();
        paths.Insert(0, LevelSelection.MenuPath);
        EditorBuildSettings.scenes = paths.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
    }
    public static void AddGenerated(string path)
    {
        var catalog = LevelCatalog.Default;
        if (!catalog) throw new System.InvalidOperationException("Missing Resources/LevelCatalog.asset");
        catalog.RefreshPaths();
        if (!string.IsNullOrEmpty(path) && catalog.Find(path) == null)
        {
            catalog.levels.Add(new LevelCatalog.Entry {
                scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path), scenePath = path,
                displayName = System.IO.Path.GetFileNameWithoutExtension(path).Replace('_', ' '),
                description = "Test floor"
            });
        }
        EditorUtility.SetDirty(catalog);
        SyncBuildScenes(catalog);
        AssetDatabase.SaveAssets();
    }
}
