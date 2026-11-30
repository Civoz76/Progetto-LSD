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
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Validate outside Play Mode.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            throw new OperationCanceledException("Validation cancelled; scenes were not changed.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            LevelGenerator.EnsureBuildScenes(null);
            var common = EditorSceneManager.OpenScene(SessionController.CommonPath);
            ValidateObjects(common);
            var sessions = UnityEngine.Object.FindObjectsByType<SessionController>();
            if (sessions.Length != 1) throw new Exception("Common must contain exactly one session");
            var session = sessions[0];
            if (!session.home || !session.result || !session.hud || !session.startButton || !session.gameplayHud ||
                !session.levelIntro || !session.senseWheel || !session.menuCamera)
                throw new Exception("Common UI references incomplete");
            if (session.player || session.exit || session.cameraShake || session.gameplayHud.player)
                throw new Exception("Common must not serialize references to a floor");
            if (UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>().Length != 1 ||
                UnityEngine.Object.FindObjectsByType<AtmosphereAudio>().Length != 1)
                throw new Exception("Common must contain one EventSystem and one atmosphere audio controller");
            InputConfiguration.Validate();
            foreach (var entry in EditorBuildSettings.scenes.Where(e => e.enabled && e.path != SessionController.CommonPath))
            {
                var floor = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Additive);
                try
                {
                    ValidateObjects(floor);
                    var roots = floor.GetRootGameObjects();
                    var contexts = roots.SelectMany(r => r.GetComponentsInChildren<LevelContext>(true)).ToArray();
                    if (contexts.Length != 1 || contexts[0].transform.parent)
                        throw new Exception(entry.path + " needs one root LevelContext");
                    var context = contexts[0];
                    if (!context.player || !context.exit || !context.cameraShake)
                        throw new Exception("Level references incomplete: " + entry.path);
                    if (roots.Any(r => r.GetComponentsInChildren<SessionController>(true).Length > 0 ||
                        r.GetComponentsInChildren<Canvas>(true).Any(c =>
                            c.renderMode != RenderMode.WorldSpace || !c.transform.IsChildOf(context.player.transform)) ||
                        r.GetComponentsInChildren<UnityEngine.EventSystems.EventSystem>(true).Length > 0 ||
                        r.GetComponentsInChildren<AtmosphereAudio>(true).Length > 0))
                        throw new Exception("Shared objects duplicated in " + entry.path);
                    var player = context.player;
                    if (!PrefabUtility.IsPartOfPrefabInstance(player))
                        throw new Exception("Player must be a linked prefab instance: " + entry.path);
                    if (!player.senses || !player.viewCamera || !player.aimMarker || player.bolts.Length == 0 ||
                        player.bolts.Any(b => !b) || player.inputActions != session.inputActions)
                        throw new Exception("Player references incomplete: " + entry.path);
                    Physics2D.SyncTransforms();
                    HoleVerification.ValidateScene();
                    if (Physics2D.OverlapCircle(player.transform.position, player.radius, player.walls))
                        throw new Exception("Player spawns inside wall: " + entry.path);
                    foreach (var creature in UnityEngine.Object.FindObjectsByType<CreatureController>())
                    {
                        if (creature.patrol == null || creature.patrol.Length == 0 || creature.patrol.Any(t => !t) ||
                            creature.scentTrail == null || creature.scentTrail.Length == 0 || creature.scentTrail.Any(t => !t))
                            throw new Exception("Creature references incomplete: " + creature.name + " in " + entry.path);
                        if (Physics2D.OverlapCircle(creature.transform.position, .34f, creature.walls))
                            throw new Exception("Creature spawns inside wall: " + creature.name + " in " + entry.path);
                    }
                }
                finally { EditorSceneManager.CloseScene(floor, true); }
            }
            var shader = Shader.Find("LSD/Sensory");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new Exception("Sensory shader has errors");
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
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
    static void ValidateObjects(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0)
                    throw new Exception("Missing script on " + t.name + " in " + scene.path);
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                if (!text.font) throw new Exception("Missing TMP font on " + text.name);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (!material || !material.shader || material.shader.name != "LSD/Sensory")
                        throw new Exception("Invalid material or shader on " + renderer.name);
        }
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
