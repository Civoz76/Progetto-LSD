using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor.SceneManagement;
using ProjectLSD;

public static class CreatureVerification
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Get(object obj, string field) => obj.GetType().GetField(field, Flags).GetValue(obj);
    static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Flags).SetValue(obj, value);
    static void Call(object obj, string method) => obj.GetType().GetMethod(method, Flags).Invoke(obj, null);
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    public static void Run()
    {
        Check(Application.isBatchMode, "Use an isolated batch project");
        HoleVerification.Run();
        try
        {
            var creature = UnityEngine.Object.FindAnyObjectByType<CreatureController>();
            var player = creature.player;
            var senses = creature.senses;
            Set(creature.session, "<Playing>k__BackingField", true);
            Call(creature, "Start");
            senses.impactClip = null;
            // Opposite sides of the authored divider: smell must not require sight.
            creature.transform.position = new Vector3(-3, 5, -.4f);
            player.transform.position = new Vector3(-5, 5, -.4f);
            Physics2D.SyncTransforms();
            Check(Physics2D.Linecast(creature.transform.position, player.transform.position, creature.walls), "Test needs an intervening wall");
            creature.smellRadius = 1;
            Set(creature, "chaseUntil", Time.time - 1);
            Call(creature, "FixedUpdate");
            Check((float)Get(creature, "chaseUntil") < Time.time, "Outside smell radius must not detect player");
            creature.smellRadius = 4;
            Call(creature, "FixedUpdate");
            Check((float)Get(creature, "chaseUntil") > Time.time, "Smell must detect through walls");
            Check(Vector2.Distance((Vector2)Get(creature, "target"), player.transform.position) < .01f, "Smell must update chase destination");
            Check((int)Get(senses, "cursor") == 0, "Moving creature must not emit echoes");
            creature.smellRadius = 0;
            Set(creature, "chaseUntil", Time.time - 1);
            Call(creature, "FixedUpdate");
            Check((float)Get(creature, "chaseUntil") < Time.time, "Zero radius disables smell");
            // Bolt hits the authored creature collider, producing an echo without killing it.
            creature.transform.position = new Vector3(-9, -6, -.4f);
            Physics2D.SyncTransforms();
            Check(creature.gameObject.layer == 10 && creature.GetComponent<CircleCollider2D>(), "Authored creature impact collider missing");
            var bolt = player.bolts[0]; Call(bolt, "Awake");
            bolt.Launch(new Vector3(-11, -6), Vector2.right * 150);
            Call(bolt, "FixedUpdate");
            Check((int)Get(bolt, "bounces") == 1 && bolt.transform.position.x < -9, "Bolt must hit creature before passing through");
            var echoes = (Vector4[])Get(senses, "creatureEchoes");
            Check(echoes[0].w > 0 && creature.gameObject.activeSelf, "Bolt impact must reveal, not kill, creature");
            senses.Pulse(player.transform.position, 1.8f, 0, 0);
            Check(echoes[1].w == 0, "Player footsteps must not reveal creature");
            File.WriteAllText("Builds/creature-checks.txt", "PASS: silent movement, configurable smell range, detection through walls, zero disables smell, chase target, authored collider, direct bolt impact, bolt reveal, no footstep reveal.\n");
            Debug.Log("LSD CREATURE CHECKS PASSED");
        }
        finally { EditorSceneManager.OpenScene(ProjectBuild.ScenePath); }
        ProjectBuild.WebGL();
    }
}
