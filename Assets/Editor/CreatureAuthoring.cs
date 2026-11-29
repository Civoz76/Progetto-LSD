using UnityEditor;
using UnityEngine;
using ProjectLSD;

public static class CreatureAuthoring
{
    [MenuItem("Project LSD/Duplicate selected monster")]
    static void DuplicateSelected()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var source = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInChildren<CreatureController>(true) : null;
        if (!source)
        {
            Debug.LogWarning("Select a monster or its group in the Hierarchy first.");
            return;
        }
        var copy = Duplicate(source);
        Undo.RegisterCreatedObjectUndo(copy.transform.parent.gameObject, "Duplicate monster");
        Selection.activeGameObject = copy.transform.parent.gameObject;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(copy.gameObject.scene);
    }

    // Editor-only: each body, patrol and scent pool is saved in the scene.
    public static CreatureController Duplicate(CreatureController source)
    {
        var root = new GameObject("Monster group").transform;
        root.SetParent(FindActorsParent(source), true);
        root.position = source.transform.position;
        var copy = Object.Instantiate(source, root, true);
        copy.name = "Monster";
        copy.transform.position = source.transform.position;
        var patrol = new GameObject("Patrol").transform;
        patrol.SetParent(root, false);
        copy.patrol = new Transform[source.patrol.Length];
        for (int i = 0; i < copy.patrol.Length; i++)
            copy.patrol[i] = Object.Instantiate(source.patrol[i], patrol, true);
        var scent = new GameObject("Scent trail").transform;
        scent.SetParent(root, false);
        copy.scentTrail = new Renderer[source.scentTrail.Length];
        for (int i = 0; i < copy.scentTrail.Length; i++)
            copy.scentTrail[i] = Object.Instantiate(source.scentTrail[i], scent, true);
        return copy;
    }

    static Transform FindActorsParent(CreatureController source)
    {
        // Search the source scene, including inactive containers and legacy copies
        // that were created directly below the floor. Never nest monster groups.
        foreach (var sceneRoot in source.gameObject.scene.GetRootGameObjects())
            foreach (var candidate in sceneRoot.GetComponentsInChildren<Transform>(true))
                if (string.Equals(candidate.name, "Actors", System.StringComparison.OrdinalIgnoreCase))
                    return candidate;

        var parent = source.transform.parent;
        while (parent && parent.name == "Monster group") parent = parent.parent;
        return parent;
    }
}
