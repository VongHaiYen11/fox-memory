using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Fox Memory > Add Level 1 Puzzle Pieces
/// Puts 4 puzzle pieces in Level 1's hardest stretch (x 212-238): the two pits around the
/// 1-tile stepping stone, the tall pillar that needs a double jump, and the last pit.
/// Positions are the sprite centre. Foxy's body reaches 1.3 above the feet, a jump 3.6, a double jump about 6.6.
/// Safe to run again: it replaces the pieces under Collectibles/Puzzle Pieces.
public static class Level1PuzzleSetup
{
    const string ScenePath = "Assets/Scenes/Level1.unity";
    const string PrefabPath = "Assets/Prefab/Puzzle.prefab";

    static readonly (string name, Vector2 pos)[] Pieces =
    {
        // Over the first pit (x 213-217): only caught with a full jump from the ledge, not by dropping.
        ("Puzzle 1 - First Pit", new Vector2(215.5f, 7.5f)),
        // Between the stepping stone and the pillar: caught on the way up of the double jump.
        ("Puzzle 2 - Pillar Climb", new Vector2(220.5f, 9.5f)),
        // High above the pillar top (surface y 8): needs a double jump from the pillar.
        ("Puzzle 3 - Above Pillar", new Vector2(227.5f, 13.5f)),
        // Low over the last pit, below the floating block: dive for it, then double jump to get out.
        ("Puzzle 4 - Last Pit Dive", new Vector2(233.5f, 4f)),
    };

    [MenuItem("Fox Memory/Add Level 1 Puzzle Pieces")]
    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab)
        {
            MemoryItemSetup.Run();
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!prefab) { Debug.LogError("Level 1 puzzle: Puzzle prefab could not be created."); return; }
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);   // reload after the scene switch
        }

        var collectibles = GameObject.Find("Collectibles");
        if (!collectibles) { Debug.LogError("Level 1 puzzle: no 'Collectibles' object in the scene."); return; }

        var group = collectibles.transform.Find("Puzzle Pieces");
        if (group)
        {
            for (int i = group.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(group.GetChild(i).gameObject);
        }
        else
        {
            var go = new GameObject("Puzzle Pieces");
            Undo.RegisterCreatedObjectUndo(go, "Add Level 1 puzzle pieces");
            go.transform.SetParent(collectibles.transform, false);
            group = go.transform;
        }

        foreach (var (name, pos) in Pieces)
        {
            var piece = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(piece, "Add Level 1 puzzle pieces");
            piece.name = name;
            piece.transform.SetParent(group, false);
            piece.transform.position = new Vector3(pos.x, pos.y, 0f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = group.gameObject;
        Debug.Log("Level 1 puzzle: placed 4 puzzle pieces between x 215 and 234.");
    }
}
