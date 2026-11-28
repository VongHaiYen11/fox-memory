// Turns Foxy into prefabs shared by both levels:
//   Assets/Prefab/Foxy.prefab          made from Level 1's Foxy, exactly as it is (Level 1's animator)
//   Assets/Prefab/Foxy_Level2.prefab   prefab VARIANT of Foxy.prefab; its only change is Level 2's own animator
//                                      (Assets/Level2/Animations/L2_Foxy.controller)
// Level 1's Foxy is connected to Foxy.prefab in place (same object, same settings, camera link kept).
// Level 2's Foxy is replaced by an instance of Foxy_Level2.prefab at the same position / parent / name, and
// everything in the scene that pointed at the old Foxy (camera target, ...) is pointed at the new one.
// Changes to Foxy.prefab (movement, physics, collider...) now reach both levels; animations stay separate.
// Run from the menu:  Fox Memory > Create Foxy Prefabs (Level 1 + Level 2)   (safe to run again)

using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FoxyPrefabSetup
{
    const string Level1Scene = "Assets/Scenes/Level1.unity";
    const string Level2Scene = "Assets/Scenes/Level2.unity";
    public const string BasePrefabPath = "Assets/Prefab/Foxy.prefab";
    public const string Level2PrefabPath = "Assets/Prefab/Foxy_Level2.prefab";

    [MenuItem("Fox Memory/Create Foxy Prefabs (Level 1 + Level 2)")]
    static void RunFromMenu() => Run(true);

    public static bool Run(bool interactive)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[FoxyPrefab] Exit Play Mode first."); return false; }
        if (interactive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

        // ------------------------------------------------------------ 1. base prefab from Level 1's Foxy
        var scene1 = EditorSceneManager.OpenScene(Level1Scene, OpenSceneMode.Single);
        var foxy1 = FindFoxy(scene1);
        if (!foxy1) { Debug.LogError("[FoxyPrefab] No Foxy (FoxyController) found in Level 1."); return false; }

        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
        if (!basePrefab)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(foxy1))
            {
                Debug.LogError($"[FoxyPrefab] Level 1's Foxy is already linked to another prefab " +
                               $"({PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(foxy1)}); not changing it.");
                return false;
            }
            basePrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(foxy1, BasePrefabPath, InteractionMode.AutomatedAction);
            if (!basePrefab) { Debug.LogError("[FoxyPrefab] Could not save " + BasePrefabPath); return false; }
            EditorSceneManager.MarkSceneDirty(scene1);
            EditorSceneManager.SaveScene(scene1);
            Debug.Log($"[FoxyPrefab] Created {BasePrefabPath} from Level 1's Foxy and linked Level 1's Foxy to it.");
        }
        else if (!basePrefab.GetComponent<FoxyController>() || !basePrefab.GetComponent<Animator>())
        {
            string msg = $"{BasePrefabPath} already exists but is not a playable Foxy (no FoxyController / Animator - " +
                         "probably a placeholder dragged in from a scene). Delete or rename it, then run this again so it " +
                         "can be made from Level 1's Foxy. Nothing was changed.";
            if (interactive) EditorUtility.DisplayDialog("Create Foxy Prefabs", msg, "OK");
            Debug.LogError("[FoxyPrefab] " + msg);
            return false;
        }
        else if (!IsInstanceOf(foxy1, basePrefab))
            Debug.LogWarning($"[FoxyPrefab] {BasePrefabPath} already exists but Level 1's Foxy is not linked to it; left Level 1 unchanged.");

        // ------------------------------------------------------------ 2. Level 2 variant (own animator)
        var l2Ctrl = Level2GameplaySetup.Level2FoxyAnimator();
        if (!l2Ctrl) { Debug.LogError("[FoxyPrefab] Could not get Level 2's Foxy animator."); return false; }
        var variant = AssetDatabase.LoadAssetAtPath<GameObject>(Level2PrefabPath);
        if (!variant)
        {
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            temp.GetComponent<Animator>().runtimeAnimatorController = l2Ctrl;
            variant = PrefabUtility.SaveAsPrefabAsset(temp, Level2PrefabPath);   // an instance saved as a prefab = a variant
            Object.DestroyImmediate(temp);
            if (!variant) { Debug.LogError("[FoxyPrefab] Could not save " + Level2PrefabPath); return false; }
            Debug.Log($"[FoxyPrefab] Created variant {Level2PrefabPath} (animator: {AssetDatabase.GetAssetPath(l2Ctrl)}).");
        }

        // ------------------------------------------------------------ 3. Level 2's Foxy -> variant instance
        var scene2 = EditorSceneManager.OpenScene(Level2Scene, OpenSceneMode.Single);
        var foxy2 = FindFoxy(scene2);
        if (!foxy2) { Debug.LogError("[FoxyPrefab] No Foxy found in Level 2."); return false; }
        if (!IsInstanceOf(foxy2, variant))
        {
            ReplaceWithPrefab(foxy2, variant);
            EditorSceneManager.MarkSceneDirty(scene2);
            EditorSceneManager.SaveScene(scene2);
            Debug.Log("[FoxyPrefab] Level 2's Foxy is now an instance of " + Level2PrefabPath);
        }
        AssetDatabase.SaveAssets();
        return true;
    }

    public static GameObject FindFoxy(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
             .Select(t => t.gameObject)
             .FirstOrDefault(g => g.GetComponent<FoxyController>()) ??
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
             .Select(t => t.gameObject).FirstOrDefault(g => g.name.StartsWith("Foxy"));

    static bool IsInstanceOf(GameObject go, GameObject prefab) =>
        PrefabUtility.IsPartOfPrefabInstance(go) &&
        PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == AssetDatabase.GetAssetPath(prefab);

    /// Puts an instance of `prefab` where `old` is (parent, sibling order, position, name, active state),
    /// re-points every reference in the scene from `old` (or its components) to the new one, then deletes `old`.
    public static GameObject ReplaceWithPrefab(GameObject old, GameObject prefab)
    {
        var scene = old.scene;
        var t = old.transform;
        var fresh = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        fresh.transform.SetParent(t.parent, false);
        fresh.transform.SetSiblingIndex(t.GetSiblingIndex());
        fresh.transform.SetPositionAndRotation(t.position, t.rotation);
        fresh.name = old.name;
        fresh.SetActive(old.activeSelf);

        foreach (var root in scene.GetRootGameObjects())
            foreach (var comp in root.GetComponentsInChildren<Component>(true))
            {
                if (!comp || comp.gameObject == old || comp.gameObject == fresh) continue;
                var so = new SerializedObject(comp);
                var p = so.GetIterator();
                bool changed = false;
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || !p.objectReferenceValue) continue;
                    var v = p.objectReferenceValue;
                    if (v == old) { p.objectReferenceValue = fresh; changed = true; }
                    else if (v is Component c && c.gameObject == old)
                    {
                        var match = fresh.GetComponent(c.GetType());
                        if (match) { p.objectReferenceValue = match; changed = true; }
                    }
                }
                if (changed) so.ApplyModifiedPropertiesWithoutUndo();
            }

        Object.DestroyImmediate(old);
        return fresh;
    }
}
