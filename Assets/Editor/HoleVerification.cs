using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectLSD;

public static class HoleVerification
{
    const string PrefabPath = "Assets/Prefabs/FloorHole.prefab";
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Require(bool condition, string message) { if (!condition) throw new Exception("Hole check failed: " + message); }
    static object Get(object target, string field) => target.GetType().GetField(field, PrivateInstance).GetValue(target);
    static void Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, PrivateInstance).Invoke(target, args);

    public static void ValidateScene()
    {
        Require(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), "missing reusable prefab");
        var holes = UnityEngine.Object.FindObjectsByType<FloorHole>();
        Require(holes.Length >= 1, "no authored hole instances");
        foreach (var hole in holes)
        {
            var collider = hole.GetComponent<BoxCollider2D>();
            Require(hole.gameObject.layer == FloorHole.Layer && collider.enabled && !collider.isTrigger, "hole collider/layer: " + hole.name);
            Require(collider.offset == Vector2.zero && Vector2.Distance(collider.size, Vector2.one * .88f) < .001f,
                "resize via Transform Scale, not by changing the opening collider: " + hole.name);
            Require(hole.transform.lossyScale.x > 0 && hole.transform.lossyScale.y > 0, "positive rectangle dimensions required");
            Require(hole.fallSound && hole.fallDuration > 0, "missing fall cue");
            Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hole.gameObject) == PrefabPath, "hole is not linked to prefab");
        }
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        var creature = UnityEngine.Object.FindAnyObjectByType<CreatureController>();
        Require(!Physics2D.OverlapPoint(player.transform.position, FloorHole.Mask), "player starts in a hole");
        Require(!Physics2D.OverlapCircle(creature.transform.position, .34f, FloorHole.Mask), "creature starts in a hole");
    }

    // Runs only on existing authored objects, then reloads the scene to discard all test changes.
    public static void Run()
    {
        Require(Application.isBatchMode, "run in an isolated batch validation project");
        ProjectBuild.Validate();
        try
        {
            var holes = UnityEngine.Object.FindObjectsByType<FloorHole>();
            var hole = Array.Find(holes, h => h.transform.position.x < -5);
            Require(hole, "reception test instance missing");
            Physics2D.SyncTransforms();
            Require(FloorHole.Crosses(new Vector2(-11, -4), new Vector2(-5, -4), out var found, out var entry) && found == hole,
                "sweep must catch a whole hole between two endpoints");
            Require(entry.x < -7 && entry.x > -8, "entry must be at near edge");
            Require(!FloorHole.Crosses(new Vector2(-11, -6), new Vector2(-5, -6), out _, out _), "safe parallel path must not fall");
            Require(FloorHole.Crosses(hole.transform.position, hole.transform.position, out _, out _), "starting inside must be detected");

            Vector3 position = hole.transform.position, scale = hole.transform.localScale;
            hole.transform.localScale = new Vector3(4, 1.2f, 1);
            hole.transform.rotation = Quaternion.Euler(0, 0, 30);
            Physics2D.SyncTransforms();
            Require(FloorHole.Crosses(hole.transform.TransformPoint(-1, 0, 0), hole.transform.TransformPoint(1, 0, 0), out _, out _),
                "scaled and rotated rectangle sweep");
            Require(!FloorHole.Crosses(hole.transform.TransformPoint(-1, 1, 0), hole.transform.TransformPoint(1, 1, 0), out _, out _),
                "scaled rectangle near miss");
            hole.transform.localScale = scale; hole.transform.rotation = Quaternion.identity;
            Physics2D.SyncTransforms();

            var session = UnityEngine.Object.FindAnyObjectByType<SessionController>();
            typeof(SessionController).GetField("<Playing>k__BackingField", PrivateInstance).SetValue(session, true);
            var bolt = session.player.bolts[0];
            hole.fallSound = null; bolt.senses.impactClip = null; // No audio device required in batch mode.
            Call(bolt, "Awake");
            Vector3 boltScale = bolt.transform.localScale;
            bolt.Launch(new Vector3(-10, -4), Vector2.right * 300);
            Call(bolt, "FixedUpdate");
            Require(bolt.Falling && bolt.Active && (int)Get(bolt, "bounces") == 0, "fast bolt should fall without bouncing");
            Require((int)Get(bolt.senses, "cursor") == 0, "fall should not create a floor-impact echo");
            for (int i = 0; i < 60; i++) Call(bolt, "FixedUpdate");
            Require(!bolt.Active && !bolt.visual.enabled && (int)Get(bolt.senses, "cursor") == 0, "fallen bolt returns to pool without a delayed impact");
            bolt.Launch(new Vector3(-10, -6), Vector2.right * 12);
            Require(bolt.Active && !bolt.Falling && bolt.visual.enabled && bolt.transform.localScale == boltScale, "pooled bolt resets after falling");

            hole.transform.position = new Vector3(-15, -4, .15f);
            Physics2D.SyncTransforms();
            bolt.Launch(new Vector3(-10, -4), Vector2.left * 400);
            Call(bolt, "FixedUpdate");
            Require(!bolt.Falling && (int)Get(bolt, "bounces") == 1, "a wall before the hole must bounce first");
            hole.transform.position = position;
            Physics2D.SyncTransforms();

            var creature = UnityEngine.Object.FindAnyObjectByType<CreatureController>();
            Call(creature, "Start");
            AssertSafeRoute(creature, new Vector2(-2, 2), new Vector2(2, 2));
            AssertSafeRoute(creature, session.player.transform.position, session.exit.position);
            Call(creature, "FindPath", new Vector2(-2, 2), new Vector2(-.5f, 2.5f));
            Require((bool)Get(creature, "pathFound") && !Physics2D.OverlapCircle((Vector2)Get(creature, "pathDestination"), .34f, FloorHole.Mask),
                "an investigation target inside a hole must stop at a safe destination");

            // Both neighbouring grid centres are clear; only a swept edge test detects this narrow opening.
            hole.transform.position = new Vector3(.5f, 5, .15f);
            hole.transform.localScale = new Vector3(.08f, 3, 1);
            Physics2D.SyncTransforms(); Call(creature, "Start");
            AssertSafeRoute(creature, new Vector2(0, 5), new Vector2(1, 5));
            Vector2 stopped = ProjectLSD.Motion.Move(new Vector2(0, 5), new Vector2(1, 0), .34f, creature.walls.value | FloorHole.Mask);
            Require(stopped.x < .2f, "physical steering must stop before a narrow hole even during a chase");

            hole.transform.position = new Vector3(-4, -3.5f, .15f);
            hole.transform.localScale = new Vector3(1.5f, 3.5f, 1);
            Physics2D.SyncTransforms(); Call(creature, "Start");
            Call(creature, "FindPath", new Vector2(-10, -4), new Vector2(0, 4));
            Require(!(bool)Get(creature, "pathFound"), "a blocked passage must not fall back to walking toward the target");

            File.WriteAllText("Builds/hole-checks.txt", "PASS: linked prefab, scaled/rotated sweeps, near miss, starting inside, fast bolt fall, no impact echo, pool reuse, wall-before-hole ordering, creature detours, safe target inside hole, narrow-hole edges, blocked passage, exit connectivity.\n");
            Debug.Log("LSD HOLE CHECKS PASSED");
        }
        finally { EditorSceneManager.OpenScene(ProjectBuild.ScenePath); }
    }
    static void AssertSafeRoute(CreatureController creature, Vector2 from, Vector2 to)
    {
        Call(creature, "FindPath", from, to);
        Require((bool)Get(creature, "pathFound"), "expected a connected safe route");
        var points = (List<Vector2>)Get(creature, "path");
        foreach (Vector2 point in points)
        {
            Vector2 d = point - from;
            Require(!Physics2D.CircleCast(from, .34f, d.normalized, d.magnitude, creature.walls.value | FloorHole.Mask), "route crosses an obstacle");
            from = point;
        }
        Vector2 end = (Vector2)Get(creature, "pathDestination"), last = end - from;
        Require(!Physics2D.CircleCast(from, .34f, last.normalized, last.magnitude, creature.walls.value | FloorHole.Mask), "final approach crosses an obstacle");
    }
}
