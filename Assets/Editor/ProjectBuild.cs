using TMPro;
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ProjectLSD;

public static class ProjectBuild
{
    public const string ScenePath = "Assets/Scenes/Floor100.unity";
    [MenuItem("Project LSD/Validate authored scene")]
    public static void Validate()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0)
                    throw new Exception("Missing script on " + t.name);
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                if (!text.font) throw new Exception("Missing TMP font on " + text.name);
        }
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach (Material material in renderer.sharedMaterials)
                    if (!material || !material.shader || material.shader.name != "LSD/Sensory")
                        throw new Exception("Invalid material or shader on " + renderer.name);
        var session = UnityEngine.Object.FindAnyObjectByType<SessionController>();
        if (!session || !session.player || !session.home || !session.result || !session.hud || !session.startButton || !session.exit)
            throw new Exception("Session references incomplete");
        var player = session.player;
        InputConfiguration.Validate();
        HoleVerification.ValidateScene();
        if (!player.senses || !player.viewCamera || !player.aimMarker || player.bolts.Length < 4) throw new Exception("Player references incomplete");
        if (Physics2D.OverlapCircle(player.transform.position, player.radius, player.walls)) throw new Exception("Player spawns inside wall");
        foreach (var creature in UnityEngine.Object.FindObjectsByType<CreatureController>())
        {
            if (creature.patrol == null || creature.patrol.Length < 2 || creature.scentTrail == null || creature.scentTrail.Length < 20)
                throw new Exception("Creature references incomplete: " + creature.name);
            if (Physics2D.OverlapCircle(creature.transform.position, .34f, creature.walls))
                throw new Exception("Creature spawns inside wall: " + creature.name);
        }
        var shader = Shader.Find("LSD/Sensory");
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new Exception("Sensory shader has errors");
        // Keep original and generated scene files untouched, and retain the complete level list.
        LevelGenerator.EnsureBuildScenes(null);
        PlayerSettings.companyName = "Project LSD";
        PlayerSettings.productName = "Project LSD";
        PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.runInBackground = false;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.template = "PROJECT:LSD";
        PlayerSettings.colorSpace = ColorSpace.Gamma;
        QualitySettings.antiAliasing = 0; QualitySettings.vSyncCount = 0;
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Builds");
        File.WriteAllText("Builds/validation.txt", "PASS: authored scene, component references, spawn clearance, shader compilation, build settings.\n");
        Debug.Log("LSD VALIDATION PASSED");
    }
    [MenuItem("Project LSD/Build WebGL")]
    public static void WebGL()
    {
        Validate();
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = "Builds/WebGL", target = BuildTarget.WebGL,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("WebGL build failed: " + report.summary.result);
        Debug.Log("LSD WEBGL BUILD PASSED: " + report.summary.totalSize + " bytes");
    }
}
