// Makes the existing Level1 scene playable, without moving or redesigning anything in it:
// imports the Sunny Land animation frames, builds animation clips + animator controllers,
// and adds physics, colliders and gameplay scripts to the player, enemies, items, crates,
// spikes, tilemaps and camera that are already in the scene.
// Run from the menu:  Fox Memory > Set Up Level 1 Gameplay   (safe to run again)

using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class Level1GameplaySetup
{
    const string Art = "Assets/Sunny-land-files/Assets/";
    const string AnimDir = "Assets/Level1/Animations";
    const string ScenePath = "Assets/Scenes/Level1.unity";
    const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
    const int PPU = 16;

    const int OrderItems = 10, OrderEnemies = 15, OrderPlayer = 20;

    static readonly Vector2 PivotBottom = new Vector2(0.5f, 0f);
    static readonly Vector2 PivotCenter = new Vector2(0.5f, 0.5f);
    static readonly Vector2 PivotFrogFeet = new Vector2(0.5f, 5f / 32f);   // frog art has 5px of empty space under its feet

    [MenuItem("Fox Memory/Set Up Level 1 Gameplay")]
    static void RunFromMenu() => Run(true);

    public static bool Run(bool interactive)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Level1Setup] Exit Play Mode first.");
            return false;
        }

        var active = SceneManager.GetActiveScene();
        if (active.path != ScenePath)
        {
            if (interactive) { if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false; }
            else if (active.isDirty) { Debug.LogError($"[Level1Setup] '{active.name}' has unsaved changes; open Level1 or save first."); return false; }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        // ------------------------------------------------------------ sprites
        string foxy = Art + "Characters/Foxy/";
        var requests = new List<(string folder, Vector2 pivot)>
        {
            (foxy + "idle/sprites", PivotBottom), (foxy + "run/sprites", PivotBottom), (foxy + "jump/sprites", PivotBottom),
            (foxy + "crouch/sprites", PivotBottom), (foxy + "hurt/sprites", PivotBottom), (foxy + "LookUp/sprites", PivotBottom), (foxy + "climb/sprites", PivotBottom), (foxy + "Roll/sprites", PivotBottom),
            (Art + "Characters/Opossum/opossum", PivotBottom),
            (Art + "Characters/frog/Sprites/idle", PivotFrogFeet), (Art + "Characters/frog/Sprites/jump", PivotFrogFeet),
            (Art + "Characters/eagle/Sprites/attack", PivotBottom),
            (Art + "Misc/Sunnyland items/Sprites/cherry", PivotCenter), (Art + "Misc/Sunnyland items/Sprites/gem", PivotCenter),
            (Art + "Misc/Sunnyland FX/Sprites/enemy-death", PivotCenter), (Art + "Misc/Sunnyland FX/Sprites/item-feedback", PivotCenter),
        };

        // Remember where hand-placed enemies stand before their sprites' pivots change.
        var feet = new Dictionary<SpriteRenderer, float>();
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (sr.sprite && IsGroundEnemy(AssetDatabase.GetAssetPath(sr.sprite))) feet[sr] = sr.bounds.min.y;

        AssetDatabase.StartAssetEditing();
        try { foreach (var (folder, pivot) in requests) foreach (var f in Pngs(folder)) ConfigureSprite(f, pivot); }
        finally { AssetDatabase.StopAssetEditing(); }

        Sprite[] F(string folder) => Pngs(folder).Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).ToArray();
        var idle = F(foxy + "idle/sprites");
        var run = F(foxy + "run/sprites");
        var jump = F(foxy + "jump/sprites");
        var crouch = F(foxy + "crouch/sprites");
        var hurt = F(foxy + "hurt/sprites");
        var lookUp = F(foxy + "LookUp/sprites");
        var climb = F(foxy + "climb/sprites");
        var roll = F(foxy + "Roll/sprites");
        var opossum = F(Art + "Characters/Opossum/opossum");
        var frogIdle = F(Art + "Characters/frog/Sprites/idle");
        var frogJump = F(Art + "Characters/frog/Sprites/jump");
        var eagle = F(Art + "Characters/eagle/Sprites/attack");
        var cherry = F(Art + "Misc/Sunnyland items/Sprites/cherry");
        var gem = F(Art + "Misc/Sunnyland items/Sprites/gem");
        var enemyDeath = F(Art + "Misc/Sunnyland FX/Sprites/enemy-death");
        var itemFeedback = F(Art + "Misc/Sunnyland FX/Sprites/item-feedback");
        if (new[] { idle, run, jump, crouch, hurt, lookUp, climb, roll, opossum, frogIdle, frogJump, eagle, cherry, gem, enemyDeath, itemFeedback }
            .Any(a => a.Length == 0 || a.Any(s => s == null)))
        {
            Debug.LogError("[Level1Setup] Some animation frames failed to load.");
            return false;
        }

        // ------------------------------------------------------------ clips + controllers
        EnsureFolder(AnimDir);
        var foxyCtrl = BuildFoxyController(
            Clip("Foxy_Idle", idle, 8, true), Clip("Foxy_Run", run, 12, true),
            Clip("Foxy_Jump", new[] { jump[0] }, 10, true), Clip("Foxy_Fall", new[] { jump[1] }, 10, true),
            Clip("Foxy_Crouch", crouch, 12, false), Clip("Foxy_LookUp", lookUp, 10, true), Clip("Foxy_Hurt", hurt, 10, true),
            Clip("Foxy_Climb", climb, 10, true), Clip("Foxy_Roll", roll, 16, false));
        var opossumCtrl = SingleStateController("Opossum", Clip("Opossum_Run", opossum, 12, true));
        var eagleCtrl = SingleStateController("Eagle", Clip("Eagle_Fly", eagle, 10, true));
        var cherryCtrl = SingleStateController("Cherry", Clip("Cherry_Idle", cherry, 10, true));
        var gemCtrl = SingleStateController("Gem", Clip("Gem_Idle", gem, 8, true));
        var frogCtrl = BuildFrogController(Clip("Frog_Idle", frogIdle, 8, true),
            Clip("Frog_Jump", new[] { frogJump[0] }, 10, true), Clip("Frog_Fall", new[] { frogJump[1] }, 10, true));

        // ------------------------------------------------------------ scene objects
        var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
        int players = 0, walkers = 0, frogs = 0, eagles = 0, items = 0, crates = 0, hazards = 0;
        Transform playerTf = null;

        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var go = sr.gameObject;
            string path = sr.sprite ? AssetDatabase.GetAssetPath(sr.sprite) : "";
            string file = Path.GetFileNameWithoutExtension(path);

            if (go.GetComponent<FoxyController>() || go.name.StartsWith("Foxy"))
            {
                SetupPlayer(go, sr, idle[0], foxyCtrl, actions);
                playerTf = go.transform; players++;
            }
            else if (path.Contains("/Characters/Opossum/"))
            {
                SetupEnemy<WalkerEnemy>(go, sr, opossum[0], opossumCtrl, enemyDeath, feet, 3f);
                var c = Get<CapsuleCollider2D>(go);
                c.direction = CapsuleDirection2D.Horizontal; c.size = new Vector2(1.6f, 1.1f); c.offset = new Vector2(0f, 0.55f);
                walkers++;
            }
            // (also by name: a frog whose sprite went missing, e.g. a slice of the old frog-jump sheet)
            else if (path.Contains("/Characters/frog/") || go.name.StartsWith("frog", System.StringComparison.OrdinalIgnoreCase)
                     || go.name.StartsWith("Frog "))
            {
                SetupEnemy<FrogEnemy>(go, sr, frogIdle[0], frogCtrl, enemyDeath, feet, 2.5f);
                var c = Get<CapsuleCollider2D>(go);
                c.direction = CapsuleDirection2D.Horizontal; c.size = new Vector2(1.4f, 1.15f); c.offset = new Vector2(0f, 0.575f);
                frogs++;
            }
            else if (path.Contains("/Characters/eagle/"))
            {
                SetupEnemy<EagleEnemy>(go, sr, eagle[0], eagleCtrl, enemyDeath, feet, 4f);
                var rb = Get<Rigidbody2D>(go);
                rb.bodyType = RigidbodyType2D.Kinematic;
                var c = Get<CapsuleCollider2D>(go);
                c.direction = CapsuleDirection2D.Horizontal; c.size = new Vector2(1.5f, 1.2f); c.offset = new Vector2(0f, 1.1f);
                eagles++;
            }
            else if (path.Contains("/Sprites/cherry/") || path.Contains("/Sprites/gem/"))
            {
                bool isCherry = path.Contains("/cherry/");
                sr.sprite = isCherry ? cherry[0] : gem[0];
                sr.sortingOrder = OrderItems;
                Get<Animator>(go).runtimeAnimatorController = isCherry ? cherryCtrl : gemCtrl;
                var c = Get<CircleCollider2D>(go);
                c.isTrigger = true;
                c.radius = isCherry ? 0.45f : 0.42f;
                c.offset = isCherry ? new Vector2(-0.125f, 0f) : Vector2.zero;   // cherry art sits left of centre
                var item = Get<Collectible>(go);
                item.type = isCherry ? CollectibleType.Cherry : CollectibleType.Gem;
                item.pickupFx = itemFeedback;
                items++;
            }
            else if (file == "crate" || file == "big-crate")
            {
                var b = sr.sprite.bounds;
                var c = Get<BoxCollider2D>(go);
                c.isTrigger = false;
                c.size = b.size; c.offset = b.center;
                crates++;
            }
            else if (file.StartsWith("spike"))
            {
                var b = sr.sprite.bounds;
                var c = Get<BoxCollider2D>(go);
                c.isTrigger = true;
                c.size = new Vector2(b.size.x * 0.8f, b.size.y * 0.6f);
                c.offset = new Vector2(b.center.x, b.min.y + c.size.y * 0.5f);
                Get<Hazard>(go);
                hazards++;
            }
            else continue;
            EditorUtility.SetDirty(go);
        }

        SetupTilemaps();
        int ladders = SetupTreeHouseLadders();
        SetupCameraAndHud(playerTf, idle[0], cherry[0], gem[0]);

        var scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Level1Setup] Done: player {players}, opossums {walkers}, frogs {frogs}, eagles {eagles}, " +
                  $"items {items}, crates {crates}, spikes {hazards}, ladders {ladders}.");
        if (players != 1) Debug.LogWarning($"[Level1Setup] Expected exactly 1 player object named 'Foxy...', found {players}.");
        return true;
    }

    // ================================================================ scene setup
    static void SetupPlayer(GameObject go, SpriteRenderer sr, Sprite idle, RuntimeAnimatorController ctrl, InputActionAsset actions)
    {
        go.tag = "Player";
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
        c.direction = CapsuleDirection2D.Vertical;
        c.size = new Vector2(0.8f, 1.3f);
        c.offset = new Vector2(0f, 0.65f);
        Get<Animator>(go).runtimeAnimatorController = ctrl;
        var fc = Get<FoxyController>(go);
        fc.actions = actions;
    }

    static void SetupEnemy<T>(GameObject go, SpriteRenderer sr, Sprite first, RuntimeAnimatorController ctrl,
                              Sprite[] deathFx, Dictionary<SpriteRenderer, float> feet, float range) where T : EnemyBase
    {
        bool wasReplaced = sr.sprite != first;
        sr.sprite = first;
        sr.sortingOrder = OrderEnemies;
        // A hand-placed enemy whose sprite gets swapped (e.g. a sliced frog-jump frame) keeps standing where it stood.
        if (wasReplaced && feet.TryGetValue(sr, out float y))
            go.transform.position = new Vector3(go.transform.position.x, y, go.transform.position.z);

        var rb = Get<Rigidbody2D>(go);
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 3f;
        rb.mass = 20f;   // Foxy can't shove enemies around
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        Get<Animator>(go).runtimeAnimatorController = ctrl;
        var e = Get<T>(go);
        e.artFacesLeft = true;
        e.patrolRange = range;
        e.deathFx = deathFx;
    }

    static bool IsGroundEnemy(string path) => path.Contains("/Characters/Opossum/") || path.Contains("/Characters/frog/");

    static void SetupTilemaps()
    {
        foreach (var tm in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var go = tm.gameObject;
            // All tilemaps are fully solid: platforms block Foxy from below (head bonk) as well as from above.
            const bool oneWay = false;
            var tc = Get<TilemapCollider2D>(go);
            tc.compositeOperation = Collider2D.CompositeOperation.Merge;
            var rb = Get<Rigidbody2D>(go);
            rb.bodyType = RigidbodyType2D.Static;
            var comp = Get<CompositeCollider2D>(go);
            comp.geometryType = CompositeCollider2D.GeometryType.Polygons;
            comp.usedByEffector = oneWay;
            if (oneWay)
            {
                var eff = Get<PlatformEffector2D>(go);
                eff.useOneWay = true;
                eff.surfaceArc = 160f;
                eff.useColliderMask = false;
            }
            else if (go.GetComponent<PlatformEffector2D>()) Object.DestroyImmediate(go.GetComponent<PlatformEffector2D>());
            EditorUtility.SetDirty(go);
        }
    }

    // The tree house art has a ladder painted on it (pixels x 44-58, from the bottom up to the balcony)
    // and a balcony floor (planks x 14-103, top edge at y 43). Adds, as children of each tree house:
    //   "Ladder"         - empty object with a trigger collider + Ladder script (climbable)
    //   "Balcony Floor"  - empty object with a solid collider to stand on
    static int SetupTreeHouseLadders()
    {
        int count = 0;
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!sr.sprite || sr.sprite.name != "tree-house") continue;
            var sp = sr.sprite;
            float ppu = sp.pixelsPerUnit;
            float flip = sr.flipX ? -1f : 1f;
            // pixel (x, y) in the image -> local position
            Vector2 L(float px, float py) => new Vector2((px - sp.pivot.x) / ppu * flip, (py - sp.pivot.y) / ppu);
            var house = sr.transform;

            var floorGo = Child(house, "Balcony Floor");
            var floor = Get<BoxCollider2D>(floorGo);
            floor.isTrigger = false;
            Vector2 fMin = L(14, 39), fMax = L(104, 43);
            floor.offset = Vector2.zero;
            floor.size = new Vector2(Mathf.Abs(fMax.x - fMin.x), fMax.y - fMin.y);
            floorGo.transform.localPosition = (fMin + fMax) * 0.5f;

            var ladderGo = Child(house, "Ladder");
            var box = Get<BoxCollider2D>(ladderGo);
            box.isTrigger = true;
            Vector2 lMin = L(46, 0), lMax = L(56, 43);
            float above = 0.7f;   // reaches a bit above the balcony so Foxy can climb down from it
            box.offset = Vector2.zero;
            box.size = new Vector2(Mathf.Abs(lMax.x - lMin.x), lMax.y - lMin.y + above);
            ladderGo.transform.localPosition = new Vector2((lMin.x + lMax.x) * 0.5f, (lMin.y + lMax.y + above) * 0.5f);
            var ladder = Get<Ladder>(ladderGo);
            ladder.topPlatform = floor;

            EditorUtility.SetDirty(floorGo); EditorUtility.SetDirty(ladderGo);
            count++;
        }
        return count;
    }

    static GameObject Child(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t) return t.gameObject;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    static void SetupCameraAndHud(Transform player, Sprite lives, Sprite cherry, Sprite gem)
    {
        var cam = Camera.main ? Camera.main : Object.FindAnyObjectByType<Camera>();
        if (cam)
        {
            var follow = Get<CameraFollow2D>(cam.gameObject);
            follow.target = player;
            var sky = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).FirstOrDefault(s => s.name == "Sky & Sea");
            follow.maxTop = sky ? sky.bounds.max.y : 15f;
            follow.minBottom = 0.25f;
            if (player)
            {
                var p = cam.transform.position;
                cam.transform.position = new Vector3(Mathf.Max(player.position.x, p.x), p.y, p.z);
            }
            EditorUtility.SetDirty(cam.gameObject);
        }

        var hudGo = GameObject.Find("HUD");
        if (!hudGo) hudGo = new GameObject("HUD");
        var hud = Get<GameHUD>(hudGo);
        hud.livesIcon = lives; hud.cherryIcon = cherry; hud.gemIcon = gem;
        EditorUtility.SetDirty(hudGo);
    }

    // ================================================================ animation assets
    static AnimationClip Clip(string name, Sprite[] frames, float fps, bool loop)
    {
        var clip = new AnimationClip { frameRate = fps };
        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        var keys = new ObjectReferenceKeyframe[frames.Length + 1];
        for (int i = 0; i < frames.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
        keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / fps, value = frames[frames.Length - 1] }; // hold last frame its full duration
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        string path = $"{AnimDir}/{name}.anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing == null) { AssetDatabase.CreateAsset(clip, path); return clip; }
        EditorUtility.CopySerialized(clip, existing);
        existing.name = name;
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static AnimatorController NewController(string name)
    {
        string path = $"{AnimDir}/{name}.controller";
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
        return AnimatorController.CreateAnimatorControllerAtPath(path);
    }

    static AnimatorController SingleStateController(string name, AnimationClip clip)
    {
        var ctrl = NewController(name);
        var s = ctrl.layers[0].stateMachine.AddState(clip.name.Split('_').Last());
        s.motion = clip;
        ctrl.layers[0].stateMachine.defaultState = s;
        return ctrl;
    }

    static AnimatorController BuildFoxyController(AnimationClip idle, AnimationClip run, AnimationClip jump, AnimationClip fall,
                                                  AnimationClip crouch, AnimationClip lookUp, AnimationClip hurt, AnimationClip climb, AnimationClip roll)
    {
        var ctrl = NewController("Foxy");
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("VelY", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("LookUp", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Hurt", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Climb", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("AirJump", AnimatorControllerParameterType.Trigger);
        var sm = ctrl.layers[0].stateMachine;

        AnimatorState S(string n, AnimationClip c, Vector3 pos) { var s = sm.AddState(n, pos); s.motion = c; return s; }
        var sIdle = S("Idle", idle, new Vector3(300, 0));
        var sRun = S("Run", run, new Vector3(550, 0));
        var sJump = S("Jump", jump, new Vector3(300, 150));
        var sFall = S("Fall", fall, new Vector3(550, 150));
        var sCrouch = S("Crouch", crouch, new Vector3(50, 100));
        var sLook = S("LookUp", lookUp, new Vector3(50, -100));
        var sHurt = S("Hurt", hurt, new Vector3(300, -150));
        var sClimb = S("Climb", climb, new Vector3(50, 250));
        var sRoll = S("Roll", roll, new Vector3(550, 300));
        sm.defaultState = sIdle;

        const AnimatorConditionMode If = AnimatorConditionMode.If, IfNot = AnimatorConditionMode.IfNot,
                                    Gt = AnimatorConditionMode.Greater, Lt = AnimatorConditionMode.Less;

        var any = sm.AddAnyStateTransition(sHurt);
        Instant(any); any.canTransitionToSelf = false; any.AddCondition(If, 0, "Hurt");
        T(sHurt, sIdle, (IfNot, 0, "Hurt"));

        var toClimb = sm.AddAnyStateTransition(sClimb);
        Instant(toClimb); toClimb.canTransitionToSelf = false; toClimb.AddCondition(If, 0, "Climb");
        T(sClimb, sIdle, (IfNot, 0, "Climb"));

        // Double jump: a quick spin (roll frames), then the normal fall pose.
        var toRoll = sm.AddAnyStateTransition(sRoll);
        Instant(toRoll); toRoll.canTransitionToSelf = true; toRoll.AddCondition(If, 0, "AirJump");
        var rollDone = sRoll.AddTransition(sFall);
        Instant(rollDone); rollDone.hasExitTime = true; rollDone.exitTime = 1f;
        T(sRoll, sIdle, (If, 0, "Grounded"));

        T(sIdle, sRun, (Gt, 0.1f, "Speed"), (If, 0, "Grounded"));
        T(sRun, sIdle, (Lt, 0.1f, "Speed"));
        foreach (var ground in new[] { sIdle, sRun, sCrouch, sLook })
        {
            T(ground, sJump, (IfNot, 0, "Grounded"), (Gt, 0.1f, "VelY"));
            T(ground, sFall, (IfNot, 0, "Grounded"), (Lt, -0.5f, "VelY"));
        }
        T(sJump, sFall, (Lt, -1.5f, "VelY"));   // hold the rising pose through the apex
        T(sJump, sIdle, (If, 0, "Grounded"), (Lt, 0.1f, "VelY"));
        T(sFall, sIdle, (If, 0, "Grounded"));
        T(sIdle, sCrouch, (If, 0, "Crouch"));
        T(sRun, sCrouch, (If, 0, "Crouch"));
        T(sCrouch, sIdle, (IfNot, 0, "Crouch"));
        T(sIdle, sLook, (If, 0, "LookUp"));
        T(sLook, sIdle, (IfNot, 0, "LookUp"));
        return ctrl;
    }

    static AnimatorController BuildFrogController(AnimationClip idle, AnimationClip jump, AnimationClip fall)
    {
        var ctrl = NewController("Frog");
        ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("VelY", AnimatorControllerParameterType.Float);
        var sm = ctrl.layers[0].stateMachine;
        var sIdle = sm.AddState("Idle", new Vector3(300, 0)); sIdle.motion = idle;
        var sJump = sm.AddState("Jump", new Vector3(550, -60)); sJump.motion = jump;
        var sFall = sm.AddState("Fall", new Vector3(550, 60)); sFall.motion = fall;
        sm.defaultState = sIdle;
        T(sIdle, sJump, (AnimatorConditionMode.IfNot, 0, "Grounded"), (AnimatorConditionMode.Greater, 0f, "VelY"));
        T(sIdle, sFall, (AnimatorConditionMode.IfNot, 0, "Grounded"), (AnimatorConditionMode.Less, 0f, "VelY"));
        T(sJump, sFall, (AnimatorConditionMode.Less, 0f, "VelY"));
        T(sJump, sIdle, (AnimatorConditionMode.If, 0, "Grounded"));
        T(sFall, sIdle, (AnimatorConditionMode.If, 0, "Grounded"));
        return ctrl;
    }

    static void T(AnimatorState from, AnimatorState to, params (AnimatorConditionMode mode, float threshold, string param)[] conds)
    {
        var t = from.AddTransition(to);
        Instant(t);
        foreach (var c in conds) t.AddCondition(c.mode, c.threshold, c.param);
    }

    // Pixel-art frame animation: switch immediately, no blending and no waiting for the clip to end.
    static void Instant(AnimatorStateTransition t)
    {
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = 0f;
        t.offset = 0f;
    }

    // ================================================================ import helpers
    static IEnumerable<string> Pngs(string folder) =>
        Directory.GetFiles(folder, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p, System.StringComparer.Ordinal);

    static void ConfigureSprite(string path, Vector2 pivot)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        var s = new TextureImporterSettings();
        imp.ReadTextureSettings(s);
        bool ok = imp.textureType == TextureImporterType.Sprite && imp.spriteImportMode == SpriteImportMode.Single &&
                  Mathf.Approximately(imp.spritePixelsPerUnit, PPU) && imp.filterMode == FilterMode.Point &&
                  !imp.mipmapEnabled && imp.textureCompression == TextureImporterCompression.Uncompressed &&
                  s.spriteAlignment == (int)SpriteAlignment.Custom && s.spritePivot == pivot;
        if (ok) return;

        s.textureType = TextureImporterType.Sprite;
        s.spriteMode = (int)SpriteImportMode.Single;
        s.spritePixelsPerUnit = PPU;
        s.filterMode = FilterMode.Point;
        s.mipmapEnabled = false;
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = pivot;
        s.spriteMeshType = SpriteMeshType.Tight;
        s.wrapMode = TextureWrapMode.Clamp;
        imp.SetTextureSettings(s);
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
    }

    static T Get<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();   // (Unity "fake null" in the editor, so no ?? here)
        return c ? c : go.AddComponent<T>();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
