// Makes Level 3 playable (run after 'Create Level 3 Scene'), without moving anything in it:
//   - Foxy: the placeholder sprite is replaced by a copy of Level 2's playable Foxy (same physics, collider,
//     FoxyController settings), at the same position. Level 3 has its OWN Foxy animations
//     (Assets/Level3/Animations/L3_Foxy*.anim + L3_Foxy.controller), copied once from Level 1 and never
//     overwritten afterwards, so editing them doesn't change Level 1 or 2.
//   - Opossums / Frogs / Eagles / Cherries / Gems: each placeholder sprite is replaced by an instance of its prefab
//     (Assets/Prefab), which brings its collider, rigidbody, animator and script. Same position, name and parent.
//   - Ground / Platforms tilemaps: solid, merged into one composite collider each (like Levels 1 and 2).
//     The Field ground and platform tiles use the Grid collider shape: exact 1.125 x 1.125 squares, so the
//     surfaces are perfectly flat (the sprite outline would make small bumps on the tree canopies).
//   - Decor Back / Decor Front tilemaps and the sunset background: no colliders (scenery).
//   - Camera follows Foxy; HUD icons set.
// Run from the menu:  Fox Memory > Set Up Level 3 Gameplay   (safe to run again)

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class Level3GameplaySetup
{
    const string ScenePath = "Assets/Scenes/Level3.unity";
    const string Level2Scene = "Assets/Scenes/Level2.unity";
    const string Level1FoxyController = "Assets/Level1/Animations/Foxy.controller";
    const string AnimDir = "Assets/Level3/Animations";
    const string Level3FoxyController = AnimDir + "/L3_Foxy.controller";
    const string TileDir = "Assets/Level3/Tiles";
    const string PrefabDir = "Assets/Prefab/";
    const string Items = "Assets/Sunny-land-files/Assets/Misc/Sunnyland items/Sprites/";
    const string FoxyIdle = "Assets/Sunny-land-files/Assets/Characters/Foxy/idle/sprites/f-01.png";

    static readonly HashSet<string> SolidTilemaps = new HashSet<string> { "Ground", "Platforms" };
    static readonly HashSet<string> SceneryTilemaps = new HashSet<string> { "Decor Back", "Decor Front" };
    // Field sheet tiles that make up ground and platforms (index = row * 16 + column): 3x3 ground, column, strip,
    // single block, tree canopy strip. These get the Grid collider shape.
    static readonly int[] TerrainTiles = { 0, 1, 2, 3, 16, 17, 18, 19, 32, 33, 34, 35, 48, 49, 50, 51, 61, 62, 63 };
    // Placeholder group name -> prefab it becomes.
    static readonly (string root, string group, string prefab)[] Swaps =
    {
        ("Enemies", "Opossums", "Opossum"), ("Enemies", "Frogs", "Frog"), ("Enemies", "Eagles", "Eagle"),
        ("Collectibles", "Cherries", "Cherry"), ("Collectibles", "Gems", "Gem"),
    };

    [MenuItem("Fox Memory/Set Up Level 3 Gameplay")]
    static void RunFromMenu() => Run(true);

    public static bool Run(bool interactive)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Level3Setup] Exit Play Mode first."); return false; }
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
        {
            Debug.LogError("[Level3Setup] No Level3.unity yet: run 'Fox Memory > Create Level 3 Scene' first.");
            return false;
        }
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (interactive) { if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false; }
            else if (SceneManager.GetActiveScene().isDirty) { Debug.LogError("[Level3Setup] Save the open scene first."); return false; }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var scene = SceneManager.GetActiveScene();

        // ------------------------------------------------------------ animations (Level 3's own Foxy copy)
        var foxyCtrl = Level3FoxyAnimator();
        if (!foxyCtrl)
        {
            Debug.LogError($"[Level3Setup] {Level1FoxyController} is missing. Run 'Fox Memory > Set Up Level 1 Gameplay' once first.");
            return false;
        }

        // ------------------------------------------------------------ player
        var foxy = SetupFoxy(scene, foxyCtrl);
        if (!foxy) return false;

        // ------------------------------------------------------------ enemies + collectibles -> prefabs
        int swapped = 0, kept = 0;
        foreach (var (root, group, prefabName) in Swaps)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + prefabName + ".prefab");
            if (!prefab) { Debug.LogError($"[Level3Setup] Missing {PrefabDir}{prefabName}.prefab"); continue; }
            var parent = scene.GetRootGameObjects().FirstOrDefault(g => g.name == root)?.transform.Find(group);
            if (!parent) { Debug.LogWarning($"[Level3Setup] No {root}/{group} in the scene."); continue; }
            foreach (Transform child in parent.Cast<Transform>().ToList())
            {
                if (PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) == prefab) { kept++; continue; }   // already done
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                inst.transform.SetParent(parent, false);
                inst.transform.SetSiblingIndex(child.GetSiblingIndex());
                inst.transform.position = child.position;
                inst.name = child.name;
                Object.DestroyImmediate(child.gameObject);
                swapped++;
            }
        }

        // ------------------------------------------------------------ tilemaps
        SetTerrainTilesToGrid();
        int solid = 0, scenery = 0;
        var other = new List<string>();
        foreach (var tm in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = tm.name.Trim();
            if (SolidTilemaps.Contains(n)) { MakeSolid(tm); solid++; }
            else if (SceneryTilemaps.Contains(n)) { RemoveColliders(tm.gameObject); scenery++; }
            else other.Add(tm.name);
        }
        if (other.Count > 0)
            Debug.LogWarning("[Level3Setup] Tilemaps left as they are (not in the solid or scenery list): " + string.Join(", ", other));
        var env = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Environment");
        var bg = env ? env.transform.Find("Background") : null;
        if (bg) RemoveColliders(bg.gameObject, includeChildren: true);

        // ------------------------------------------------------------ check enemies / items
        var problems = new List<string>();
        int enemies = 0, items = 0;
        foreach (var e in Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            enemies++;
            if (!e.GetComponent<Collider2D>() || !e.GetComponent<Rigidbody2D>() || !HasController(e.gameObject)) problems.Add(e.name);
        }
        foreach (var c in Object.FindObjectsByType<Collectible>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            items++;
            var col = c.GetComponent<Collider2D>();
            if (!col || !col.isTrigger || !HasController(c.gameObject)) problems.Add(c.name);
        }
        if (problems.Count > 0)
            Debug.LogWarning("[Level3Setup] Missing a collider, rigidbody or animator (check the prefab): " + string.Join(", ", problems));

        // ------------------------------------------------------------ camera + HUD
        var cam = Camera.main ? Camera.main : Object.FindAnyObjectByType<Camera>();
        var follow = cam ? cam.GetComponent<CameraFollow2D>() : null;
        if (follow) { follow.target = foxy.transform; EditorUtility.SetDirty(follow); }
        else Debug.LogWarning("[Level3Setup] No CameraFollow2D on the camera.");
        var hudGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "HUD") ?? new GameObject("HUD");
        var hud = hudGo.GetComponent<GameHUD>() ? hudGo.GetComponent<GameHUD>() : hudGo.AddComponent<GameHUD>();
        hud.livesIcon = AssetDatabase.LoadAssetAtPath<Sprite>(FoxyIdle);
        hud.cherryIcon = AssetDatabase.LoadAssetAtPath<Sprite>(Items + "cherry/cherry-1.png");
        hud.gemIcon = AssetDatabase.LoadAssetAtPath<Sprite>(Items + "gem/gem-1.png");
        EditorUtility.SetDirty(hud);

        // ------------------------------------------------------------ build settings + save
        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Level3Setup] Done: Foxy (animator {Level3FoxyController}), {swapped} placeholders swapped for prefabs " +
                  $"({kept} already were), solid tilemaps {solid}, scenery tilemaps {scenery}, enemies {enemies}, items {items}" +
                  $"{(problems.Count > 0 ? $" ({problems.Count} need a look, see warning)" : "")}.");
        return true;
    }

    // ================================================================ player
    /// Replaces the placeholder Foxy with a copy of Level 2's playable Foxy (keeps its tuned settings),
    /// then gives it Level 3's animator. A Foxy that is already playable is only re-checked.
    static GameObject SetupFoxy(Scene scene, RuntimeAnimatorController ctrl)
    {
        var existing = Object.FindObjectsByType<FoxyController>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        GameObject foxy;
        if (existing) foxy = existing.gameObject;
        else
        {
            var placeholder = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                                    .Select(s => s.gameObject).FirstOrDefault(g => g.name.StartsWith("Foxy"));
            if (!placeholder) { Debug.LogError("[Level3Setup] No 'Foxy' object in Level 3."); return null; }

            // While Level 2 is open next to Level 3, switch Level 3's lights off (URP complains about two global lights).
            var lights = scene.GetRootGameObjects().Where(g => g.activeSelf && g.name.Contains("Light")).ToList();
            foreach (var l in lights) l.SetActive(false);
            var l2 = EditorSceneManager.OpenScene(Level2Scene, OpenSceneMode.Additive);
            var source = l2.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FoxyController>(true)).FirstOrDefault();
            if (source)
            {
                foxy = Object.Instantiate(source.gameObject);
                SceneManager.MoveGameObjectToScene(foxy, scene);
            }
            else foxy = null;
            EditorSceneManager.CloseScene(l2, true);
            SceneManager.SetActiveScene(scene);
            foreach (var l in lights) l.SetActive(true);
            if (!foxy)
            {
                Debug.LogError("[Level3Setup] Level 2 has no playable Foxy to copy. Run 'Fox Memory > Set Up Level 2 Gameplay' first.");
                return null;
            }

            foxy.name = "Foxy";
            foxy.transform.SetParent(placeholder.transform.parent, false);
            foxy.transform.SetSiblingIndex(placeholder.transform.GetSiblingIndex());
            foxy.transform.position = placeholder.transform.position;
            Object.DestroyImmediate(placeholder);
        }
        foxy.tag = "Player";
        // Opening / closing Level 2 can unload assets held only by this script, so load the controller again.
        ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Level3FoxyController);
        var anim = foxy.GetComponent<Animator>() ? foxy.GetComponent<Animator>() : foxy.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        EditorUtility.SetDirty(foxy);
        return foxy;
    }

    // ================================================================ Level 3's own Foxy animations
    /// Returns Level 3's Foxy controller, creating it once as a copy of Level 1's (controller + every clip it uses).
    /// An existing Level 3 controller is never overwritten, so changes made to it are kept.
    static RuntimeAnimatorController Level3FoxyAnimator()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(Level3FoxyController);
        if (existing) return existing;
        var source = AssetDatabase.LoadAssetAtPath<AnimatorController>(Level1FoxyController);
        if (!source) return null;

        EnsureFolder(AnimDir);
        var clipMap = new Dictionary<AnimationClip, AnimationClip>();
        foreach (var clip in source.animationClips.Distinct())
        {
            string src = AssetDatabase.GetAssetPath(clip);
            string dst = $"{AnimDir}/L3_{clip.name}.anim";
            if (!AssetDatabase.LoadAssetAtPath<AnimationClip>(dst) && !AssetDatabase.CopyAsset(src, dst))
            {
                Debug.LogError($"[Level3Setup] Could not copy {src} to {dst}.");
                return null;
            }
            clipMap[clip] = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
        }
        if (!AssetDatabase.CopyAsset(Level1FoxyController, Level3FoxyController))
        {
            Debug.LogError($"[Level3Setup] Could not copy {Level1FoxyController} to {Level3FoxyController}.");
            return null;
        }
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Level3FoxyController);
        foreach (var layer in ctrl.layers) RemapStates(layer.stateMachine, clipMap);
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Level3Setup] Created Level 3's own Foxy animations in {AnimDir} ({clipMap.Count} clips + L3_Foxy.controller).");
        return ctrl;
    }

    static void RemapStates(AnimatorStateMachine sm, Dictionary<AnimationClip, AnimationClip> map)
    {
        foreach (var cs in sm.states)
        {
            var st = cs.state;
            if (st.motion is AnimationClip clip && map.TryGetValue(clip, out var copy)) { st.motion = copy; EditorUtility.SetDirty(st); }
            else if (st.motion is BlendTree tree) RemapTree(tree, map);
        }
        foreach (var child in sm.stateMachines) RemapStates(child.stateMachine, map);
    }

    static void RemapTree(BlendTree tree, Dictionary<AnimationClip, AnimationClip> map)
    {
        var children = tree.children;
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].motion is AnimationClip clip && map.TryGetValue(clip, out var copy)) children[i].motion = copy;
            else if (children[i].motion is BlendTree sub) RemapTree(sub, map);
        }
        tree.children = children;
        EditorUtility.SetDirty(tree);
    }

    // ================================================================ tilemaps
    static void SetTerrainTilesToGrid()
    {
        foreach (int i in TerrainTiles)
        {
            var tile = AssetDatabase.LoadAssetAtPath<Tile>($"{TileDir}/field_{i:000}.asset");
            if (!tile || tile.colliderType == Tile.ColliderType.Grid) continue;
            tile.colliderType = Tile.ColliderType.Grid;
            EditorUtility.SetDirty(tile);
        }
        AssetDatabase.SaveAssets();
    }

    /// Solid from every side: tile shapes merged into one composite collider.
    static void MakeSolid(Tilemap tm)
    {
        var go = tm.gameObject;
        tm.RefreshAllTiles();   // pick up the tiles' (Grid) collider shape
        var tc = Get<TilemapCollider2D>(go);
        tc.isTrigger = false;
        tc.compositeOperation = Collider2D.CompositeOperation.Merge;
        var rb = Get<Rigidbody2D>(go);
        rb.bodyType = RigidbodyType2D.Static;
        var comp = Get<CompositeCollider2D>(go);
        comp.isTrigger = false;
        comp.geometryType = CompositeCollider2D.GeometryType.Polygons;
        comp.usedByEffector = false;
        var eff = go.GetComponent<PlatformEffector2D>();
        if (eff) Object.DestroyImmediate(eff);
        EditorUtility.SetDirty(go);
    }

    static void RemoveColliders(GameObject go, bool includeChildren = false)
    {
        var targets = includeChildren ? go.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject) : new[] { go };
        foreach (var g in targets)
        {
            foreach (var comp in g.GetComponents<CompositeCollider2D>()) Object.DestroyImmediate(comp);
            foreach (var col in g.GetComponents<Collider2D>()) Object.DestroyImmediate(col);
            var eff = g.GetComponent<PlatformEffector2D>();
            if (eff) Object.DestroyImmediate(eff);
            var rb = g.GetComponent<Rigidbody2D>();
            if (rb) Object.DestroyImmediate(rb);
            EditorUtility.SetDirty(g);
        }
    }

    static bool HasController(GameObject go)
    {
        var a = go.GetComponent<Animator>();
        return a && a.runtimeAnimatorController;
    }

    static T Get<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c ? c : go.AddComponent<T>();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
