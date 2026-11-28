// Makes the existing Level2 scene playable, without moving or redesigning anything in it:
//   - Foxy: physics, collider, animator and the FoxyController script. Level 2 has its OWN Foxy animations
//     (Assets/Level2/Animations/L2_Foxy*.anim + L2_Foxy.controller), copied once from Level 1 and never
//     overwritten afterwards, so editing them doesn't change Level 1 and vice versa.
//   - Ladders (any tilemap whose name contains "Ladder"): climbable trigger per ladder; the platform the ladder
//     leads up to gets a 2-tile opening in its collision covered by a "Ladder Top" floor Foxy climbs through.
//   - Ground / Platforms / Floating Islands tilemaps: solid colliders (merged, like Level 1)
//   - Vines / Front Decoration tilemaps, background and trees: no colliders (pure scenery)
//   - Camera follows Foxy (clamped to the level and the background), HUD with hearts / cherries / gems
// Enemies, cherries and gems are Level 1 prefabs, which already carry their animation, physics and scripts;
// this only checks them.
// Run from the menu:  Fox Memory > Set Up Level 2 Gameplay   (safe to run again)

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class Level2GameplaySetup
{
    const string ScenePath = "Assets/Scenes/Level2.unity";
    const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
    const string Level1FoxyController = "Assets/Level1/Animations/Foxy.controller";
    const string AnimDir = "Assets/Level2/Animations";
    const string Level2FoxyController = AnimDir + "/L2_Foxy.controller";
    const string LadderRootName = "Ladder Colliders";
    const float LadderTriggerWidth = 1.2f, LadderAboveTop = 0.7f;
    const string Items = "Assets/Sunny-land-files/Assets/Misc/Sunnyland items/Sprites/";
    const string FoxyIdle = "Assets/Sunny-land-files/Assets/Characters/Foxy/idle/sprites/f-01.png";
    const int OrderPlayer = 20;

    static readonly HashSet<string> SolidTilemaps = new HashSet<string> { "Ground", "Platforms", "Floating Islands" };
    static readonly HashSet<string> SceneryTilemaps = new HashSet<string> { "Vines", "Front Decoration" };

    [MenuItem("Fox Memory/Set Up Level 2 Gameplay")]
    static void RunFromMenu() => Run(true);

    public static bool Run(bool interactive)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Level2Setup] Exit Play Mode first.");
            return false;
        }
        var active = SceneManager.GetActiveScene();
        if (active.path != ScenePath)
        {
            if (interactive) { if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false; }
            else if (active.isDirty) { Debug.LogError($"[Level2Setup] '{active.name}' has unsaved changes; open Level2 or save first."); return false; }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var scene = SceneManager.GetActiveScene();

        var foxyIdle = AssetDatabase.LoadAssetAtPath<Sprite>(FoxyIdle);
        var foxyCtrl = Level2FoxyAnimator();
        var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
        var cherryIcon = AssetDatabase.LoadAssetAtPath<Sprite>(Items + "cherry/cherry-1.png");
        var gemIcon = AssetDatabase.LoadAssetAtPath<Sprite>(Items + "gem/gem-1.png");
        if (!foxyIdle || !foxyCtrl)
        {
            Debug.LogError("[Level2Setup] Foxy sprite or animator controller missing. Run 'Fox Memory > Set Up Level 1 Gameplay' once first " +
                           $"(it creates {Level1FoxyController}, which Level 2's own copy is made from).");
            return false;
        }

        // ------------------------------------------------------------ player
        var foxy = Object.FindObjectsByType<FoxyController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(f => f.gameObject).FirstOrDefault()
                   ?? Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                            .Select(s => s.gameObject).FirstOrDefault(g => g.name.StartsWith("Foxy"));
        if (!foxy)
        {
            Debug.LogError("[Level2Setup] No object named 'Foxy...' found in the scene.");
            return false;
        }
        // Foxy comes from the Foxy_Level2 prefab variant when it exists (see FoxyPrefabSetup); its settings live in
        // the prefab, so they're not re-applied here. Without the prefab, Foxy is set up directly.
        var foxyVariant = AssetDatabase.LoadAssetAtPath<GameObject>(FoxyPrefabSetup.Level2PrefabPath);
        if (foxyVariant)
        {
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(foxy) != FoxyPrefabSetup.Level2PrefabPath)
                foxy = FoxyPrefabSetup.ReplaceWithPrefab(foxy, foxyVariant);
        }
        else SetupPlayer(foxy, foxyIdle, foxyCtrl, actions);

        // ------------------------------------------------------------ tilemaps
        int solid = 0, scenery = 0;
        var other = new List<string>();
        var solidMaps = new List<Tilemap>();
        var ladderMaps = new List<Tilemap>();
        foreach (var tm in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = tm.name.Trim();
            if (n.EndsWith("(ladder openings)")) { RemoveColliders(tm.gameObject); continue; }   // rebuilt by SetupLadders
            if (SolidTilemaps.Contains(n)) { MakeSolid(tm.gameObject); solidMaps.Add(tm); solid++; }
            else if (n.ToLowerInvariant().Contains("ladder"))
            {
                RemoveColliders(tm.gameObject); ladderMaps.Add(tm); scenery++;
                var r = tm.GetComponent<TilemapRenderer>();
                if (r && r.sortingOrder <= 0) { r.sortingOrder = 3; EditorUtility.SetDirty(r); }   // draw the ladder in front of its platform
            }
            else if (SceneryTilemaps.Contains(n)) { RemoveColliders(tm.gameObject); scenery++; }
            else other.Add(tm.name);
        }
        int ladders = SetupLadders(scene, ladderMaps, solidMaps);
        if (other.Count > 0)
            Debug.LogWarning("[Level2Setup] Tilemaps left as they are (not in the solid or scenery list): " + string.Join(", ", other));

        // Trees and the background are scenery: make sure nothing on them blocks Foxy.
        var environment = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Environment");
        if (environment)
        {
            var trees = environment.transform.Find("Trees");
            if (trees) RemoveColliders(trees.gameObject, includeChildren: true);
            var bg = environment.transform.Find("Background");
            if (bg) RemoveColliders(bg.gameObject);
        }

        // ------------------------------------------------------------ enemies + items (prefabs: check only)
        int enemies = 0, items = 0;
        var problems = new List<string>();
        foreach (var e in Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            enemies++;
            if (!e.GetComponent<Collider2D>() || !e.GetComponent<Rigidbody2D>() || !HasController(e.gameObject))
                problems.Add(e.name);
        }
        foreach (var c in Object.FindObjectsByType<Collectible>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            items++;
            var col = c.GetComponent<Collider2D>();
            if (!col || !col.isTrigger || !HasController(c.gameObject)) problems.Add(c.name);
        }
        if (problems.Count > 0)
            Debug.LogWarning("[Level2Setup] These enemies/items are missing a collider, rigidbody or animator (check their prefab overrides): " +
                             string.Join(", ", problems));

        // ------------------------------------------------------------ camera + HUD
        SetupCamera(scene, foxy.transform);
        var hudGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "HUD") ?? new GameObject("HUD");
        var hud = Get<GameHUD>(hudGo);
        hud.livesIcon = foxyIdle; hud.cherryIcon = cherryIcon; hud.gemIcon = gemIcon;
        EditorUtility.SetDirty(hudGo);

        // ------------------------------------------------------------ build settings + save
        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Level2Setup] Done: player '{foxy.name}' (animator {Level2FoxyController}), ladders {ladders}, " +
                  $"solid tilemaps {solid}, scenery tilemaps {scenery}, " +
                  $"enemies {enemies}, items {items}{(problems.Count > 0 ? $" ({problems.Count} need a look, see warning)" : "")}.");
        return true;
    }

    // ================================================================ setup steps
    static void SetupPlayer(GameObject go, Sprite idle, RuntimeAnimatorController ctrl, InputActionAsset actions)
    {
        go.tag = "Player";
        var sr = Get<SpriteRenderer>(go);
        sr.sprite = idle;
        sr.sortingOrder = OrderPlayer;
        var rb = Get<Rigidbody2D>(go);
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 3f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
        var c = Get<CapsuleCollider2D>(go);
        c.isTrigger = false;
        c.direction = CapsuleDirection2D.Vertical;
        c.size = new Vector2(0.8f, 1.3f);
        c.offset = new Vector2(0f, 0.65f);
        Get<Animator>(go).runtimeAnimatorController = ctrl;
        var fc = Get<FoxyController>(go);
        fc.actions = actions;
        EditorUtility.SetDirty(go);
    }

    /// Solid from every side (like Level 1): tile shapes merged into one composite collider.
    static void MakeSolid(GameObject go)
    {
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
            // Composite first (it depends on the rigidbody / tilemap collider).
            foreach (var comp in g.GetComponents<CompositeCollider2D>()) Object.DestroyImmediate(comp);
            foreach (var col in g.GetComponents<Collider2D>()) Object.DestroyImmediate(col);
            var eff = g.GetComponent<PlatformEffector2D>();
            if (eff) Object.DestroyImmediate(eff);
            var rb = g.GetComponent<Rigidbody2D>();
            if (rb) Object.DestroyImmediate(rb);
            EditorUtility.SetDirty(g);
        }
    }

    // ================================================================ Level 2's own Foxy animations
    /// Returns Level 2's Foxy controller, creating it once as a copy of Level 1's (controller + every clip it uses).
    /// An existing Level 2 controller is never overwritten, so changes made to it are kept.
    public static RuntimeAnimatorController Level2FoxyAnimator()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(Level2FoxyController);
        if (existing) return existing;
        var source = AssetDatabase.LoadAssetAtPath<AnimatorController>(Level1FoxyController);
        if (!source) return null;

        EnsureFolder(AnimDir);
        var clipMap = new Dictionary<AnimationClip, AnimationClip>();
        foreach (var clip in source.animationClips.Distinct())
        {
            string src = AssetDatabase.GetAssetPath(clip);
            string dst = $"{AnimDir}/L2_{clip.name}.anim";
            if (!AssetDatabase.LoadAssetAtPath<AnimationClip>(dst) && !AssetDatabase.CopyAsset(src, dst))
            {
                Debug.LogError($"[Level2Setup] Could not copy {src} to {dst}.");
                return null;
            }
            clipMap[clip] = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
        }

        if (!AssetDatabase.CopyAsset(Level1FoxyController, Level2FoxyController))
        {
            Debug.LogError($"[Level2Setup] Could not copy {Level1FoxyController} to {Level2FoxyController}.");
            return null;
        }
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Level2FoxyController);
        foreach (var layer in ctrl.layers) RemapStates(layer.stateMachine, clipMap);
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Level2Setup] Created Level 2's own Foxy animations in {AnimDir} ({clipMap.Count} clips + L2_Foxy.controller).");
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

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    // ================================================================ ladders
    // A ladder = one connected group of tiles on a ladder tilemap. For each one:
    //   "Ladder N"      trigger + Ladder script, from the surface it stands on to a bit above the floor at its top
    //   "Ladder Top N"  solid box replacing the collision of the platform cells the ladder comes up through;
    //                   Foxy passes through it while climbing (Ladder.topPlatform), and walks on it otherwise.
    static int SetupLadders(Scene scene, List<Tilemap> ladderMaps, List<Tilemap> solidMaps)
    {
        var env = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Environment");
        var parent = env ? env.transform : null;

        // Undo the previous run: move opening tiles back into their tilemap, give cells back their normal
        // collision (older runs switched it off per cell) and remove the old ladder objects.
        foreach (var tm in solidMaps)
        {
            var openings = tm.transform.parent ? tm.transform.parent.Find(OpeningsName(tm)) : null;
            var om = openings ? openings.GetComponent<Tilemap>() : null;
            if (om)
            {
                om.CompressBounds();
                foreach (var cell in om.cellBounds.allPositionsWithin)
                    if (om.HasTile(cell)) MoveTile(om, tm, cell);
                Object.DestroyImmediate(openings.gameObject);
            }
            tm.CompressBounds();
            foreach (var cell in tm.cellBounds.allPositionsWithin)
                if (tm.HasTile(cell) && tm.GetColliderType(cell) == Tile.ColliderType.None)
                    tm.SetColliderType(cell, Tile.ColliderType.Sprite);
        }
        var old = parent ? parent.Find(LadderRootName) : scene.GetRootGameObjects().FirstOrDefault(g => g.name == LadderRootName)?.transform;
        if (old) Object.DestroyImmediate(old.gameObject);
        if (ladderMaps.Count == 0) return 0;

        var root = new GameObject(LadderRootName).transform;
        if (parent) root.SetParent(parent, false);

        int count = 0;
        foreach (var lm in ladderMaps)
        {
            lm.CompressBounds();
            var cells = new HashSet<Vector3Int>();
            foreach (var cell in lm.cellBounds.allPositionsWithin)
                if (lm.HasTile(cell)) cells.Add(cell);
            foreach (var group in ConnectedGroups(cells))
            {
                int xMin = group.Min(c => c.x), xMax = group.Max(c => c.x), yMin = group.Min(c => c.y), yMax = group.Max(c => c.y);
                bool SolidRow(int y) => Enumerable.Range(xMin, xMax - xMin + 1).Any(x => SolidAt(solidMaps, new Vector3Int(x, y, 0)));

                // Floor at the top: the solid rows the top of the ladder overlaps.
                int topRowMax = yMax, topRowMin = yMax + 1;
                if (SolidRow(yMax)) { topRowMin = yMax; while (topRowMin - 1 > yMin && SolidRow(topRowMin - 1)) topRowMin--; }
                // Floor at the bottom: solid rows the foot of the ladder overlaps (it stands on them, they stay solid).
                int bottomY = yMin;
                while (bottomY < topRowMin && SolidRow(bottomY)) bottomY++;

                count++;
                Vector3 lo = lm.CellToWorld(new Vector3Int(xMin, bottomY, 0));
                Vector3 hi = lm.CellToWorld(new Vector3Int(xMax + 1, yMax + 1, 0));
                float centerX = (lo.x + hi.x) * 0.5f;
                float bottom = lo.y;

                BoxCollider2D topBox = null;
                float top = hi.y;
                if (topRowMin <= topRowMax)
                {
                    float rowBottom = lm.CellToWorld(new Vector3Int(xMin, topRowMin, 0)).y;
                    float surface = rowBottom;
                    foreach (var tm in solidMaps)
                        for (int x = xMin; x <= xMax; x++)
                            for (int y = topRowMin; y <= topRowMax; y++)
                            {
                                var cell = new Vector3Int(x, y, 0);
                                if (!tm.HasTile(cell)) continue;
                                surface = Mathf.Max(surface, PhysicsTop(tm, cell));
                                MoveTile(tm, OpeningsMap(tm), cell);   // opening for the ladder: drawn, but no collision
                            }
                    var topGo = new GameObject($"Ladder Top {count}");
                    topGo.transform.SetParent(root, false);
                    topGo.transform.position = new Vector3(centerX, (rowBottom + surface) * 0.5f, 0f);
                    topBox = topGo.AddComponent<BoxCollider2D>();
                    topBox.size = new Vector2(hi.x - lo.x, surface - rowBottom);
                    top = surface;
                }

                var ladderGo = new GameObject($"Ladder {count}");
                ladderGo.transform.SetParent(root, false);
                float areaTop = top + LadderAboveTop;   // reaches above the floor so Foxy can climb down from it
                ladderGo.transform.position = new Vector3(centerX, (bottom + areaTop) * 0.5f, 0f);
                var area = ladderGo.AddComponent<BoxCollider2D>();
                area.isTrigger = true;
                area.size = new Vector2(LadderTriggerWidth, areaTop - bottom);
                ladderGo.AddComponent<Ladder>().topPlatform = topBox;
            }
        }
        foreach (var tm in solidMaps)
        {
            var tc = tm.GetComponent<TilemapCollider2D>();
            if (tc) tc.ProcessTilemapChanges();
            EditorUtility.SetDirty(tm);
        }
        return count;
    }

    static bool SolidAt(List<Tilemap> maps, Vector3Int cell) => maps.Any(m => m.HasTile(cell));

    static string OpeningsName(Tilemap solid) => solid.name.Trim() + " (ladder openings)";

    /// Collision-free tilemap next to `solid` that draws exactly like it (same transform, sorting, material).
    static Tilemap OpeningsMap(Tilemap solid)
    {
        var parent = solid.transform.parent;
        var existing = parent ? parent.Find(OpeningsName(solid)) : null;
        if (existing && existing.GetComponent<Tilemap>()) return existing.GetComponent<Tilemap>();

        var go = new GameObject(OpeningsName(solid));
        go.transform.SetParent(parent, false);
        go.transform.SetSiblingIndex(solid.transform.GetSiblingIndex() + 1);
        go.transform.localPosition = solid.transform.localPosition;
        go.transform.localRotation = solid.transform.localRotation;
        go.transform.localScale = solid.transform.localScale;
        var tm = go.AddComponent<Tilemap>();
        tm.tileAnchor = solid.tileAnchor;
        tm.orientation = solid.orientation;
        tm.color = solid.color;
        var src = solid.GetComponent<TilemapRenderer>();
        var r = go.AddComponent<TilemapRenderer>();
        if (src)
        {
            r.sortingLayerID = src.sortingLayerID;
            r.sortingOrder = src.sortingOrder;
            r.sharedMaterial = src.sharedMaterial;
            r.mode = src.mode;
        }
        return tm;
    }

    /// Moves one tile (with its color and transform) from one tilemap to another.
    static void MoveTile(Tilemap from, Tilemap to, Vector3Int cell)
    {
        var tile = from.GetTile(cell);
        if (!tile) return;
        var matrix = from.GetTransformMatrix(cell);
        var color = from.GetColor(cell);
        to.SetTile(cell, tile);
        to.SetTransformMatrix(cell, matrix);
        to.SetColor(cell, color);
        from.SetTile(cell, null);
        EditorUtility.SetDirty(from);
        EditorUtility.SetDirty(to);
    }

    /// World Y of the top of a tile's collision shape (falls back to the top of the cell).
    static float PhysicsTop(Tilemap tm, Vector3Int cell)
    {
        float cellTop = tm.CellToWorld(cell + Vector3Int.up).y;
        var sprite = tm.GetSprite(cell);
        if (!sprite || sprite.GetPhysicsShapeCount() == 0) return cellTop;
        var pts = new List<Vector2>();
        float maxY = float.NegativeInfinity;
        for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
        {
            sprite.GetPhysicsShape(i, pts);
            foreach (var p in pts) maxY = Mathf.Max(maxY, p.y);
        }
        if (float.IsNegativeInfinity(maxY)) return cellTop;
        return tm.GetCellCenterWorld(cell).y + maxY * tm.transform.lossyScale.y;
    }

    static IEnumerable<List<Vector3Int>> ConnectedGroups(HashSet<Vector3Int> cells)
    {
        var left = new HashSet<Vector3Int>(cells);
        while (left.Count > 0)
        {
            var start = left.First();
            var group = new List<Vector3Int>();
            var stack = new Stack<Vector3Int>();
            stack.Push(start); left.Remove(start);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                group.Add(c);
                foreach (var d in new[] { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down })
                    if (left.Remove(c + d)) stack.Push(c + d);
            }
            yield return group;
        }
    }

    static void SetupCamera(Scene scene, Transform player)
    {
        var cam = Camera.main ? Camera.main : Object.FindAnyObjectByType<Camera>();
        if (!cam) { Debug.LogWarning("[Level2Setup] No camera in the scene."); return; }
        var follow = Get<CameraFollow2D>(cam.gameObject);
        follow.target = player;
        follow.minBottom = 0f;   // bottom of the ground strip
        var bg = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SpriteRenderer>(true))
                      .FirstOrDefault(s => s.name == "Background");
        follow.maxTop = bg ? bg.bounds.max.y : 15f;
        var p = cam.transform.position;
        cam.transform.position = new Vector3(Mathf.Max(player.position.x, cam.orthographicSize * cam.aspect), p.y, p.z);
        EditorUtility.SetDirty(cam.gameObject);
    }

    static bool HasController(GameObject go)
    {
        var a = go.GetComponent<Animator>();
        return a && a.runtimeAnimatorController;
    }

    static T Get<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();   // (Unity "fake null" in the editor, so no ?? here)
        return c ? c : go.AddComponent<T>();
    }
}
