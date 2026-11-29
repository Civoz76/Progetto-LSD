using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectLSD;
using Object = UnityEngine.Object;

public sealed class LevelGenerator : EditorWindow
{
    const string Folder = "Assets/Scenes/Generated";
    const string AutoPlayKey = "LSD.GeneratedFloorToPlay";
    int seed = 1001, holeCount = 3, obstacleCount = 7, monsterCount = 1;
    float minimumExitDistance = 20;
    string lastGenerated;
    static readonly int Mask = (1 << 8) | FloorHole.Mask;

    [MenuItem("Project LSD/Level Generator")]
    public static void Open() { GetWindow<LevelGenerator>("Level Generator"); }

    [MenuItem("Project LSD/Play Level Selection")]
    public static void OpenSelection()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EnsureBuildScenes(null);
        EditorSceneManager.OpenScene(LevelSelection.MenuPath);
        EditorApplication.isPlaying = true;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Generate a separate test floor", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("29 x 18 units, six rooms with randomized connections. Output is a new editable scene; existing scenes are never overwritten. The seed reproduces a layout with the same settings and template.", MessageType.Info);
        seed = EditorGUILayout.IntField("Seed", seed);
        if (GUILayout.Button("New random seed")) seed = Guid.NewGuid().GetHashCode();
        monsterCount = EditorGUILayout.IntSlider("Monsters", monsterCount, 0, 8);
        holeCount = EditorGUILayout.IntSlider("Holes", holeCount, 0, 8);
        obstacleCount = EditorGUILayout.IntSlider("Obstacles", obstacleCount, 0, 14);
        minimumExitDistance = EditorGUILayout.Slider("Minimum route to stairs", minimumExitDistance, 12, 40);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Generate and inspect")) GenerateFromWindow(false);
            if (GUILayout.Button("Generate & Play")) GenerateFromWindow(true);
            if (GUILayout.Button("Play level selection")) OpenSelection();
        }
        if (!string.IsNullOrEmpty(lastGenerated)) EditorGUILayout.HelpBox("Saved: " + lastGenerated, MessageType.None);
    }

    void GenerateFromWindow(bool play)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            // Keep the Scene view from exposing the new layout before a blind playtest.
            if (play) EditorApplication.ExecuteMenuItem("Window/General/Game");
            lastGenerated = Generate(seed, holeCount, obstacleCount, minimumExitDistance, monsterCount);
            if (play)
            {
                SessionState.SetString(AutoPlayKey, lastGenerated);
                EditorApplication.isPlaying = true;
            }
        }
        catch (Exception e)
        {
            EditorSceneManager.RestoreSceneManagerSetup(previous);
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Generation failed", e.Message + "\nExisting levels were not changed.", "OK");
        }
    }

    [InitializeOnLoadMethod]
    static void RegisterPlayHook()
    {
        EditorApplication.playModeStateChanged -= OnPlayState;
        EditorApplication.playModeStateChanged += OnPlayState;
    }
    static void OnPlayState(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        string path = SessionState.GetString(AutoPlayKey, "");
        SessionState.EraseString(AutoPlayKey);
        if (path != SceneManager.GetActiveScene().path) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlaying && SceneManager.GetActiveScene().path == path)
                Object.FindAnyObjectByType<SessionController>()?.Begin();
        };
    }

    public static string Generate(int seed, int holes, int obstacles, float minimumDistance, int monsters = 1)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Generate outside Play Mode.");
        if (monsters < 0 || monsters > 8 || holes < 0 || holes > 8 || obstacles < 0 || obstacles > 14 || minimumDistance < 12 || minimumDistance > 40)
            throw new ArgumentOutOfRangeException("Use the ranges shown in the generator window.");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Scenes", "Generated");
        string path = AssetDatabase.GenerateUniqueAssetPath(Folder + "/TestFloor_" + seed + ".unity");
        if (!AssetDatabase.CopyAsset(ProjectBuild.ScenePath, path)) throw new Exception("Could not copy the authored template.");
        var random = new System.Random(seed);
        try
        {
            for (int attempt = 0; attempt < 30; attempt++)
            {
                if (EditorUtility.DisplayCancelableProgressBar("Generating test floor", "Checking layout " + (attempt + 1) + " / 30", attempt / 30f))
                    throw new OperationCanceledException("Generation cancelled.");
                var scene = EditorSceneManager.OpenScene(path);
                if (!Populate(random, holes, obstacles, minimumDistance, monsters, out int route)) continue;
                var session = Object.FindAnyObjectByType<SessionController>();
                var info = session.gameObject.AddComponent<GeneratedFloorInfo>();
                info.monsters = monsters; info.generatorVersion = 2;
                info.seed = seed; info.holes = holes; info.obstacles = obstacles;
                info.minimumExitDistance = minimumDistance; info.actualRouteLength = route;
                info.sourceScene = ProjectBuild.ScenePath;
                // Never show the template schematic as if it were the generated layout.
                foreach (Transform child in session.home.GetComponentsInChildren<Transform>(true))
                    if (child.name == "Floor schematic") child.gameObject.SetActive(false);
                if (!EditorSceneManager.SaveScene(scene, path)) throw new Exception("Could not save generated scene.");
                EnsureBuildScenes(path);
                Debug.Log("Generated " + path + ": seed " + seed + ", shortest safe route " + route + " units.");
                return path;
            }
            throw new Exception("No valid layout found after 30 attempts. Try another seed or fewer obstacles/holes.");
        }
        catch
        {
            // Only the newly created, uniquely named scene is discarded on failure.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            AssetDatabase.DeleteAsset(path);
            throw;
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    public static void EnsureBuildScenes(string generated)
    {
        LevelCatalogEditor.AddGenerated(generated);
    }

    static bool Populate(System.Random random, int holes, int obstacles, float minimumDistance, int monsters, out int routeLength)
    {
        routeLength = 0;
        var session = Object.FindAnyObjectByType<SessionController>();
        var creature = Object.FindAnyObjectByType<CreatureController>(FindObjectsInactive.Include);
        if (!creature) throw new InvalidOperationException("The template needs a monster (it may be inactive) to copy its settings.");
        creature.gridMin = FloorLayout.GridMin;
        creature.width = FloorLayout.GridWidth; creature.height = FloorLayout.GridHeight;
        session.exit.gameObject.SetActive(false);
        var wallSource = Object.FindObjectsByType<BoxCollider2D>().First(c => c.name.StartsWith("West divider"));
        var propSources = Object.FindObjectsByType<BoxCollider2D>().Where(c => c.transform.parent && c.transform.parent.name.StartsWith("Equipment")).OrderBy(c => c.name).ToArray();
        Transform wallParent = wallSource.transform.parent;
        Transform propParent = propSources[0].transform.parent;
        foreach (var hole in Object.FindObjectsByType<FloorHole>()) Object.DestroyImmediate(hole.gameObject);
        // Retain inactive source objects until cloning is complete; all changes are in the copy.
        var oldDividers = Object.FindObjectsByType<BoxCollider2D>().Where(c => c.name.Contains("divider")).ToArray();
        foreach (var c in oldDividers) c.gameObject.SetActive(false);
        foreach (var c in propSources) c.gameObject.SetActive(false);

        // A randomized spanning tree guarantees connected rooms; extra doors provide loops.
        var edges = new List<(int a, int b, bool vertical, float fixedAxis, float lo, float hi)>();
        for (int row = 0; row < 2; row++)
            for (int col = 0; col < 2; col++) edges.Add((row * 3 + col, row * 3 + col + 1, true, -4.5f + col * 9, row == 0 ? -FloorLayout.Height / 2 : 0, row == 0 ? 0 : FloorLayout.Height / 2));
        for (int col = 0; col < 3; col++) edges.Add((col, col + 3, false, 0, col == 0 ? -FloorLayout.Width / 2 : -4.5f + (col - 1) * 9, col == 2 ? FloorLayout.Width / 2 : -4.5f + col * 9));
        for (int i = edges.Count - 1; i > 0; i--) { int j = random.Next(i + 1); var e = edges[i]; edges[i] = edges[j]; edges[j] = e; }
        int[] group = { 0, 1, 2, 3, 4, 5 };
        foreach (var edge in edges)
        {
            bool door = group[edge.a] != group[edge.b] || random.NextDouble() < .6;
            int old = group[edge.b], replacement = group[edge.a];
            if (door) for (int i = 0; i < 6; i++) if (group[i] == old) group[i] = replacement;
            float middle = (edge.lo + edge.hi) * .5f + random.Next(-1, 2);
            if (door)
            {
                Wall(edge.lo, middle - 1.5f);
                Wall(middle + 1.5f, edge.hi);
            }
            else Wall(edge.lo, edge.hi);
            void Wall(float lo, float hi)
            {
                var go = Object.Instantiate(wallSource.gameObject, wallParent);
                go.name = "Generated divider"; go.SetActive(true);
                go.transform.position = edge.vertical ? new Vector3(edge.fixedAxis, (lo + hi) * .5f, 0) : new Vector3((lo + hi) * .5f, edge.fixedAxis, 0);
                go.transform.localScale = edge.vertical ? new Vector3(.5f, hi - lo, 1) : new Vector3(hi - lo, .5f, 1);
            }
        }
        foreach (var c in oldDividers) Object.DestroyImmediate(c.gameObject);
        Physics2D.SyncTransforms();
        if (!new Navigation().Connected()) return false;
        var holePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FloorHole.prefab");
        for (int i = 0; i < obstacles + holes; i++)
        {
            bool isHole = i >= obstacles, placed = false;
            for (int attempt = 0; attempt < 80; attempt++)
            {
                Vector2 position = new Vector2(random.Next(-12, 13), random.Next(-7, 8));
                Vector2 size = new Vector2(random.Next(12, 25) / 10f, random.Next(12, 25) / 10f);
                if (Physics2D.OverlapBox(position, size + Vector2.one * .9f, 0, Mask)) continue;
                GameObject go = isHole ? (GameObject)PrefabUtility.InstantiatePrefab(holePrefab, propParent) : Object.Instantiate(propSources[random.Next(propSources.Length)].gameObject, propParent);
                go.name = isHole ? "Generated hole " + (i - obstacles + 1) : "Generated equipment " + (i + 1);
                go.SetActive(true);
                go.transform.position = new Vector3(position.x, position.y, isHole ? .15f : 0);
                go.transform.localScale = new Vector3(size.x, size.y, 1);
                Physics2D.SyncTransforms();
                if (new Navigation().Connected()) { placed = true; break; }
                Object.DestroyImmediate(go); Physics2D.SyncTransforms();
            }
            if (!placed) return false;
        }
        foreach (var c in propSources) Object.DestroyImmediate(c.gameObject);
        var nav = new Navigation();
        var starts = nav.Cells.Where(i => !Physics2D.OverlapCircle(Navigation.Position(i), .9f, Mask)).ToList();
        var exits = nav.Cells.Where(i => !Physics2D.OverlapCircle(Navigation.Position(i), 1.65f, Mask)).ToList();
        for (int attempt = 0; attempt < 200 && starts.Count > 0 && exits.Count > 0; attempt++)
        {
            int start = starts[random.Next(starts.Count)], end = exits[random.Next(exits.Count)];
            var distances = nav.Distances(start);
            if (distances[end] < minimumDistance) continue;
            Place(session.exit, end);
            int firstSide = random.Next(4);
            Navigation finalNav = null;
            int entranceDistance = -1;
            for (int side = 0; side < 4; side++)
            {
                session.exit.rotation = Quaternion.Euler(0, 0, ((firstSide + side) % 4) * 90);
                session.exit.gameObject.SetActive(true);
                Physics2D.SyncTransforms();
                Vector2 approach = Navigation.Position(end) + (Vector2)session.exit.up * 2;
                Vector2 inside = session.exit.TransformPoint(new Vector3(0, .35f));
                var candidate = new Navigation();
                int approachCell = candidate.Cells.FindIndex(i => Vector2.Distance(Navigation.Position(i), approach) < .01f);
                if (approachCell < 0 || !candidate.Cells.Contains(start) || !candidate.Connected()) continue;
                Vector2 delta = inside - approach;
                if (Physics2D.CircleCast(approach, .4f, delta.normalized, delta.magnitude, Mask)) continue;
                entranceDistance = candidate.Distances(start)[candidate.Cells[approachCell]];
                if (entranceDistance < minimumDistance) continue;
                finalNav = candidate;
                break;
            }
            if (finalNav == null) continue;
            var enemies = finalNav.Cells.Where(i => Vector2.Distance(Navigation.Position(start), Navigation.Position(i)) >= Mathf.Max(7, creature.smellRadius + 2) && Vector2.Distance(Navigation.Position(end), Navigation.Position(i)) > 3).ToList();
            if (monsters > 0 && enemies.Count == 0) continue;
            Place(session.player.transform, start);
            var spawns = new List<int>();
            for (int n = 0; n < monsters && enemies.Count > 0; n++)
            {
                int cell = enemies[random.Next(enemies.Count)];
                spawns.Add(cell);
                enemies.RemoveAll(i => Vector2.Distance(Navigation.Position(i), Navigation.Position(cell)) < 2);
            }
            if (spawns.Count != monsters) continue;
            // The template contributes settings, not its previous monster count.
            foreach (var other in Object.FindObjectsByType<CreatureController>())
            {
                if (other == creature) continue;
                other.gameObject.SetActive(false);
                foreach (var mark in other.scentTrail) mark.enabled = false;
            }
            creature.gameObject.SetActive(monsters > 0);
            if (monsters == 0) foreach (var mark in creature.scentTrail) mark.enabled = false;
            for (int n = 0; n < monsters; n++)
            {
                var agent = n == 0 ? creature : CreatureAuthoring.Duplicate(creature);
                if (n > 0) agent.transform.parent.position += (Vector3)(Navigation.Position(spawns[n]) - (Vector2)agent.transform.position);
                Place(agent.transform, spawns[n]);
                for (int i = 0; i < agent.patrol.Length; i++)
                    Place(agent.patrol[i], i == 0 ? spawns[n] : finalNav.Cells[random.Next(finalNav.Cells.Count)]);
            }
            session.player.aimMarker.position = session.player.transform.position + Vector3.right * .52f;
            routeLength = entranceDistance;
            return true;
        }
        return false;
    }
    static void Place(Transform target, int cell)
    {
        Vector2 position = Navigation.Position(cell);
        target.position = new Vector3(position.x, position.y, target.position.z);
    }

    // Same one-unit grid as CreatureController, with slightly more clearance (.4 vs .34).
    sealed class Navigation
    {
        public readonly List<int> Cells = new List<int>();
        readonly List<int>[] neighbours = new List<int>[FloorLayout.CellCount];
        public static Vector2 Position(int i) => FloorLayout.GridMin + new Vector2(i % FloorLayout.GridWidth, i / FloorLayout.GridWidth);
        public Navigation()
        {
            for (int i = 0; i < FloorLayout.CellCount; i++)
                if (!Physics2D.OverlapCircle(Position(i), .4f, Mask)) { Cells.Add(i); neighbours[i] = new List<int>(); }
            foreach (int i in Cells)
            {
                foreach (int j in new[] { i - 1, i + 1, i - FloorLayout.GridWidth, i + FloorLayout.GridWidth })
                {
                    if (j < 0 || j >= FloorLayout.CellCount || neighbours[j] == null || Vector2.Distance(Position(i), Position(j)) > 1.01f) continue;
                    if (!Physics2D.CircleCast(Position(i), .4f, Position(j) - Position(i), 1, Mask)) neighbours[i].Add(j);
                }
            }
        }
        public int[] Distances(int start)
        {
            int[] distance = Enumerable.Repeat(-1, FloorLayout.CellCount).ToArray();
            var queue = new Queue<int>(); queue.Enqueue(start); distance[start] = 0;
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                foreach (int j in neighbours[i]) if (distance[j] < 0) { distance[j] = distance[i] + 1; queue.Enqueue(j); }
            }
            return distance;
        }
        public bool Connected() => Cells.Count > 40 && Cells.All(i => DistancesCached()[i] >= 0);
        int[] cached;
        int[] DistancesCached() => cached ?? (cached = Distances(Cells[0]));
    }
}
