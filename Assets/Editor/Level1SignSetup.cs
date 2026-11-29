using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Fox Memory > Organise Level 1 Signs
/// Makes Environment/Decoration/Signs, moves Level 1's existing signs into it (they keep their
/// world position), and adds 3 more signs across the level, copied from an existing one.
/// Safe to run again: the 3 added signs are replaced, the original signs are left alone.
public static class Level1SignSetup
{
    const string ScenePath = "Assets/Scenes/Level1.unity";

    // Base of each sign = the ground surface at that spot (16 px tiles, 1 unit each).
    static readonly (string name, Vector2 pos)[] NewSigns =
    {
        ("sign - before pit",       new Vector2(92.5f, 1f)),    // flat ground just before the pit at x 96-101
        ("sign - hilltop",          new Vector2(128.5f, 6f)),   // top of the hill, before the tree-house area
        ("sign - danger ahead",     new Vector2(204.5f, 7f)),   // hill top just before the pits and the tall pillar
    };

    [MenuItem("Fox Memory/Organise Level 1 Signs")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var decoration = scene.GetRootGameObjects()
            .Select(r => r.transform.Find("Decoration"))
            .FirstOrDefault(t => t);
        if (!decoration) { Debug.LogError("Level 1 signs: no Environment/Decoration in the scene."); return; }

        // 1. The Signs parent
        var signs = decoration.Find("Signs");
        if (!signs)
        {
            var go = new GameObject("Signs");
            Undo.RegisterCreatedObjectUndo(go, "Organise Level 1 signs");
            go.transform.SetParent(decoration, false);
            go.transform.localPosition = Vector3.zero;
            signs = go.transform;
        }

        // 2. Remove the signs this command added before (rerun), then move the original ones in
        var addedNames = NewSigns.Select(s => s.name).ToArray();
        foreach (Transform child in signs.Cast<Transform>().ToArray())
            if (addedNames.Contains(child.name)) Undo.DestroyObjectImmediate(child.gameObject);

        var originals = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => t.name == "sign" && t.parent != signs)
            .ToArray();
        foreach (var t in originals)
            Undo.SetTransformParent(t, signs, "Organise Level 1 signs");   // keeps world position

        var template = signs.Cast<Transform>().FirstOrDefault(t => t.name == "sign");
        if (!template) { Debug.LogError("Level 1 signs: no existing 'sign' object to copy."); return; }

        // 3. Three new signs, copies of the original (same sprite, sorting, scale)
        foreach (var (name, pos) in NewSigns)
        {
            var copy = Object.Instantiate(template.gameObject, signs);
            Undo.RegisterCreatedObjectUndo(copy, "Organise Level 1 signs");
            copy.name = name;
            copy.transform.position = new Vector3(pos.x, pos.y, template.position.z);
        }

        // Keep the children in left-to-right order in the Hierarchy
        foreach (var (t, i) in signs.Cast<Transform>().OrderBy(t => t.position.x).Select((t, i) => (t, i)).ToArray())
            t.SetSiblingIndex(i);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = signs.gameObject;
        Debug.Log($"Level 1 signs: {signs.childCount} signs under Environment/Decoration/Signs.");
    }
}
