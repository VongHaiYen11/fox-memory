using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Fox Memory > Add Level 2 Memory Items
/// - 4 puzzle pieces spread evenly along Level 2 (about x 67, 150, 210, 283)
/// - the watering can on the high floating island in the hardest stretch (x 194-241: no ground,
///   only platforms, with 2 frogs, 2 eagles and 2 spikes)
/// - Frog 3 carries the hourglass and Eagle 9 carries the rose (they glow; the item drops when defeated)
/// Safe to run again: the placed items are replaced and the carriers updated.
public static class Level2MemorySetup
{
    const string ScenePath = "Assets/Scenes/Level2.unity";

    // Sprite centre positions. Level 2: 1-unit tiles, Foxy jump 4.3 + double jump 3, body 1.3 tall.
    static readonly (string name, string prefab, Vector2 pos)[] Placed =
    {
        ("Puzzle 1",     "Puzzle",      new Vector2(67.5f, 8f)),    // in the air left of Frog 2's platform, jump from the ground
        ("Puzzle 2",     "Puzzle",      new Vector2(150.5f, 7.5f)), // over the pit at x 149-155, next to the spiked platform
        ("Puzzle 3",     "Puzzle",      new Vector2(209.5f, 8.5f)), // in the no-ground stretch, on the drop from the island to the platform
        ("Puzzle 4",     "Puzzle",      new Vector2(283.5f, 9f)),   // above the platform at x 279-287
        ("Watering Can", "WateringCan", new Vector2(224f, 13f)),    // top of the floating island at x 222-226 (surface y 12)
    };

    static readonly (string enemyPath, string prefab)[] Carriers =
    {
        ("Enemies/Frogs/Frog 3", "Hourglass"),
        ("Enemies/Eagles/Eagle 9", "Rose"),
    };

    [MenuItem("Fox Memory/Add Level 2 Memory Items")]
    public static void Run()
    {
        // Make sure the item prefabs exist (keeps any you already edited)
        string[] needed = { "Puzzle", "WateringCan", "Hourglass", "Rose" };
        if (needed.Any(n => !Load(n))) MemoryItemSetup.Run(true);
        if (needed.Any(n => !Load(n))) { Debug.LogError("Level 2 memory items: item prefabs missing."); return; }

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var roots = scene.GetRootGameObjects();
        var collectibles = roots.FirstOrDefault(r => r.name == "Collectibles");
        if (!collectibles) { Debug.LogError("Level 2 memory items: no 'Collectibles' object in the scene."); return; }

        // 1. Placed items under Collectibles/Memory Items
        var group = collectibles.transform.Find("Memory Items");
        if (group)
        {
            for (int i = group.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(group.GetChild(i).gameObject);
        }
        else
        {
            var go = new GameObject("Memory Items");
            Undo.RegisterCreatedObjectUndo(go, "Add Level 2 memory items");
            go.transform.SetParent(collectibles.transform, false);
            group = go.transform;
        }
        foreach (var (name, prefab, pos) in Placed)
        {
            var item = (GameObject)PrefabUtility.InstantiatePrefab(Load(prefab), scene);
            Undo.RegisterCreatedObjectUndo(item, "Add Level 2 memory items");
            item.name = name;
            item.transform.SetParent(group, false);
            item.transform.position = new Vector3(pos.x, pos.y, 0f);
        }

        // 2. Carrier enemies
        var sparkles = Enumerable.Range(0, 4)
            .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/misc/fx/sparkle_{i}.png")).ToArray();
        foreach (var (enemyPath, prefab) in Carriers)
        {
            var enemy = Find(roots, enemyPath);
            if (!enemy) { Debug.LogError($"Level 2 memory items: '{enemyPath}' not found, no {prefab} carrier."); continue; }
            var carrier = enemy.GetComponent<ItemCarrier>();
            if (!carrier) carrier = Undo.AddComponent<ItemCarrier>(enemy.gameObject);
            Undo.RecordObject(carrier, "Add Level 2 memory items");
            carrier.itemPrefab = Load(prefab);
            carrier.sparkleFrames = sparkles;
            EditorUtility.SetDirty(carrier);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = group.gameObject;
        Debug.Log("Level 2 memory items: 4 puzzle pieces + watering can placed; Frog 3 carries the hourglass, Eagle 9 the rose.");
    }

    static GameObject Load(string prefab) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefab/{prefab}.prefab");

    static Transform Find(GameObject[] roots, string path)
    {
        var parts = path.Split(new[] { '/' }, 2);
        var root = roots.FirstOrDefault(r => r.name == parts[0]);
        return root ? root.transform.Find(parts[1]) : null;
    }
}
