// One-time edit (2026-11-30): more enemies in Forest Floor, keeping it Easy. Run it once in the chunk workshop:
//   Fox Memory > Endless > One-time > Add Easy Enemies to Forest Floor
// It only ADDS enemies under Forest Floor's Templates (nothing of yours is moved or removed), selects them so you
// can look / adjust in the Scene view, and can be undone with Ctrl/Cmd+Z. Save the workshop to apply.
// Safe to run again: enemies it already added are not added twice. Delete this file once you're happy.
//
// Easy = on the long flat ground only, well clear of where Foxy lands after a jump, short patrols, nothing on the
// narrow platforms over the pits; the eagle flies above head height on the long stretch (only in the way of a
// double jump). Positions are chunk-local (ground surface at y 2; your layout as of the 11:40 prefab edit):
//   Opossum  x 17  ground 0-22, between the island and the tree crown, patrol 15-19 (the big gap starts at 23)
//   Opossum  x 50  long ground 38-81, 12 tiles after the landing from the big gap, patrol 47-53
//   Frog     x 60  same stretch, before the low platforms at 67+, patrol 58-62
//   Eagle    x 56  y 8.5, above the long stretch, patrol 53-59

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EndlessForestFloorEnemies
{
    const string ChunkName = "forest_floor";
    static readonly (string prefab, string name, Vector2 pos, float patrol)[] Added =
    {
        ("Opossum", "Opossum 2 (easy)", new Vector2(17f, 1.8f), 2f),
        ("Opossum", "Opossum 3 (easy)", new Vector2(50f, 1.8f), 3f),
        ("Frog", "Frog 1 (easy)", new Vector2(60f, 1.5f), 2f),
        ("Eagle", "Eagle 1 (easy)", new Vector2(56f, 8.5f), 3f),
    };

    [MenuItem("Fox Memory/Endless/One-time/Add Easy Enemies to Forest Floor")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[EndlessChunks] Exit Play Mode first."); return; }
        var ws = SceneManager.GetActiveScene();
        if (ws.path != EndlessChunkBuilder.WorkshopPath)
        {
            Debug.LogError("[EndlessChunks] Open the chunk workshop (Assets/Endless/ChunkWorkshop.unity) first.");
            return;
        }
        var chunk = ws.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EndlessChunk>(true)).FirstOrDefault(c => c.name == ChunkName);
        if (!chunk || !chunk.templates) { Debug.LogError($"[EndlessChunks] No {ChunkName} with Templates in the workshop."); return; }
        var def = AssetDatabase.LoadAssetAtPath<ChunkDefinition>($"{EndlessChunkBuilder.ChunkDir}/{ChunkName}.asset");
        if (EndlessChunkBuilder.EditedOutsideWorkshop(def, System.IO.File.GetLastWriteTime(EndlessChunkBuilder.WorkshopPath)))
        {
            Debug.LogError("[EndlessChunks] Forest Floor's prefab has edits the workshop doesn't have yet. Run " +
                           "'Fox Memory > Endless > Pull Prefab Edits into Workshop' first, then this again.");
            return;
        }

        var added = new List<Object>();
        foreach (var (prefabName, name, pos, patrol) in Added)
        {
            if (chunk.templates.Find(name)) continue;   // already added
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefab/{prefabName}.prefab");
            if (!prefab) { Debug.LogWarning($"[EndlessChunks] Missing Assets/Prefab/{prefabName}.prefab"); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ws);
            go.name = name;
            go.transform.SetParent(chunk.templates, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            var enemy = go.GetComponent<EnemyBase>();
            if (enemy) enemy.patrolRange = patrol;
            Undo.RegisterCreatedObjectUndo(go, "Add easy enemies");
            added.Add(go);
        }
        if (added.Count == 0) { Debug.Log("[EndlessChunks] Forest Floor already has these enemies."); return; }
        Selection.objects = added.ToArray();
        EditorSceneManager.MarkSceneDirty(ws);
        Debug.Log($"[EndlessChunks] Added {added.Count} enemies to Forest Floor (selected). Look them over in the Scene view, " +
                  "then save the workshop (Ctrl/Cmd+S) to apply.");
    }
}
