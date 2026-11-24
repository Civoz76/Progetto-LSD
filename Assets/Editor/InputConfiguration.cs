using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using ProjectLSD;

public static class InputConfiguration
{
    public const string AssetPath = "Assets/Input/ProjectLSD.inputactions";

    // Inspection only: never creates GameObjects or replaces scene components.
    public static void ReportAssetReferences()
    {
        var report = new StringBuilder();
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(AssetPath))
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id);
            report.AppendLine(asset.GetType().Name + "|" + asset.name + "|" + guid + "|" + id);
        }
        Directory.CreateDirectory("Builds");
        File.WriteAllText("Builds/input-references.txt", report.ToString());
    }

    public static void Validate()
    {
        var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
        if (!asset) throw new Exception("Missing input actions asset");
        foreach (string action in new[] { "Gameplay/Move", "Gameplay/AimDelta", "Gameplay/AimStick", "Gameplay/Throw", "Gameplay/CycleSense",
            "Gameplay/LightSense", "Gameplay/SoundSense", "Gameplay/ScentSense", "Gameplay/Flashlight", "System/Pause",
            "UI/Point", "UI/Click", "UI/ScrollWheel", "UI/Navigate", "UI/Submit", "UI/Cancel" })
            if (asset.FindAction(action, true).bindings.Count == 0) throw new Exception("No bindings: " + action);
        var session = UnityEngine.Object.FindAnyObjectByType<SessionController>();
        if (session.inputActions != asset || session.player.inputActions != asset)
            throw new Exception("Gameplay and session must reference the authored input asset");
        var ui = UnityEngine.Object.FindAnyObjectByType<InputSystemUIInputModule>();
        if (!ui || ui.actionsAsset != asset || !ui.point || !ui.leftClick || !ui.move || !ui.submit || !ui.cancel || !ui.scrollWheel)
            throw new Exception("Incomplete InputSystemUIInputModule configuration");
        if (UnityEngine.Object.FindAnyObjectByType<StandaloneInputModule>()) throw new Exception("Legacy UI input module still present");
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        if (settings.FindProperty("activeInputHandler").intValue != 1)
            throw new Exception("Active Input Handling must be Input System Package (New), not Both");
        Debug.Log("LSD INPUT VALIDATION PASSED");
    }
}
