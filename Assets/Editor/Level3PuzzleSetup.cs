using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Fox Memory > Add Level 3 Puzzle Pieces
/// 4 puzzle pieces spread along Level 3 (about x 53, 124, 239, 334):
/// two placed in the level, two carried by enemies (an eagle and a frog) that glow and drop the piece when defeated.
/// Level 3 enemies share names ("Frog", "Eagle"), so carriers are found by type + nearest position.
/// Safe to run again: placed pieces are replaced and carriers updated.
public static class Level3PuzzleSetup
{
    const string ScenePath = "Assets/Scenes/Level3.unity";

    // Sprite centre positions. Level 3: 1.125-unit tiles, Foxy jump 3.6 + double jump 3, body 1.3 tall.
    static readonly (string name, Vector2 pos)[] Placed =
    {
        // Above the 3-high platform stack (tile cols 46-48, surface y 11.25), over Cherry 3: jump up from the stack top.
        ("Puzzle 1", new Vector2(53.4375f, 14f)),
        // Above the small platform (tile cols 211-213, surface y 9) over Gem 19 and Frog (3)'s block: jump up from the platform.
        ("Puzzle 3", new Vector2(239.0625f, 12f)),
    };

    // Carrier = the enemy of that type nearest to the given position (where it is placed in the scene).
    static readonly (string label, System.Type type, Vector2 near)[] Carriers =
    {
        ("Puzzle 2 carrier", typeof(EagleEnemy), new Vector2(123.8f, 8.4f)),
        ("Puzzle 4 carrier", typeof(FrogEnemy), new Vector2(334.07f, 3.31f)),
    };

    [MenuItem("Fox Memory/Add Level 3 Puzzle Pieces")]
    public static void Run()
    {
        if (!Puzzle()) MemoryItemSetup.Run(true);
        if (!Puzzle()) { Debug.LogError("Level 3 puzzle: Puzzle prefab missing."); return; }

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var roots = scene.GetRootGameObjects();
        var collectibles = roots.FirstOrDefault(r => r.name == "Collectibles");
        if (!collectibles) { Debug.LogError("Level 3 puzzle: no 'Collectibles' object in the scene."); return; }

        // 1. Placed pieces under Collectibles/Puzzle Pieces
        var group = collectibles.transform.Find("Puzzle Pieces");
        if (group)
        {
            for (int i = group.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(group.GetChild(i).gameObject);
        }
        else
        {
            var go = new GameObject("Puzzle Pieces");
            Undo.RegisterCreatedObjectUndo(go, "Add Level 3 puzzle pieces");
            go.transform.SetParent(collectibles.transform, false);
            group = go.transform;
        }
        foreach (var (name, pos) in Placed)
        {
            var piece = (GameObject)PrefabUtility.InstantiatePrefab(Puzzle(), scene);
            Undo.RegisterCreatedObjectUndo(piece, "Add Level 3 puzzle pieces");
            piece.name = name;
            piece.transform.SetParent(group, false);
            piece.transform.position = new Vector3(pos.x, pos.y, 0f);
        }

        // 2. Carriers
        var sparkles = Enumerable.Range(0, 4)
            .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/misc/fx/sparkle_{i}.png")).ToArray();
        var enemies = roots.SelectMany(r => r.GetComponentsInChildren<EnemyBase>(true)).ToArray();
        foreach (var (label, type, near) in Carriers)
        {
            var enemy = enemies.Where(e => type.IsInstanceOfType(e))
                .OrderBy(e => Vector2.Distance(e.transform.position, near)).FirstOrDefault();
            if (!enemy || Vector2.Distance(enemy.transform.position, near) > 3f)
            {
                Debug.LogError($"Level 3 puzzle: no {type.Name} near {near} for {label}.");
                continue;
            }
            var carrier = enemy.GetComponent<ItemCarrier>();
            if (!carrier) carrier = Undo.AddComponent<ItemCarrier>(enemy.gameObject);
            Undo.RecordObject(carrier, "Add Level 3 puzzle pieces");
            carrier.itemPrefab = Puzzle();
            carrier.sparkleFrames = sparkles;
            EditorUtility.SetDirty(carrier);
            Debug.Log($"Level 3 puzzle: {label} = '{enemy.name}' at {(Vector2)enemy.transform.position}.", enemy);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = group.gameObject;
        Debug.Log("Level 3 puzzle: 2 pieces placed, 2 carried by enemies.");
    }

    static GameObject Puzzle() => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Puzzle.prefab");
}
