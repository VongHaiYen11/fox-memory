// Creates Level 3 ("Field") from the Kenney Field Platform tiles, with Foxy, enemies and collectibles from Level 1/2.
// LAYOUT ONLY: nothing here has a collider, rigidbody, animator or gameplay script yet (that comes in a later pass,
// like Level2GameplaySetup). Characters and items are plain sprites, so pressing Play shows a still picture.
//
// Sizes - the important part:
//   - Field tiles are 18x18 px. They are imported at 16 PPU (the same as Foxy, the enemies and the Forest tiles),
//     so one art pixel is the same size everywhere and the Pixel Perfect Camera (16 PPU, 384x216) stays crisp.
//   - So one Field tile = 18/16 = 1.125 world units, and Level 3's Grid cell size is 1.125 x 1.125 (not 1 x 1).
//   - Nothing is scaled to fit. Characters keep their prefab scale; positions are snapped to 1/16 unit (1 pixel).
//   - A tile's top edge is at y = (row + 1) * 1.125; the ground surface is at y = 3 * 1.125 = 3.375.
//
// What it makes:
//   - FieldPlatform/Tilemap/tilemap.png import: 16 PPU, Point filter, no compression (only fixed if different)
//   - Assets/Level3/Tiles/field_000..111.asset  one Tile per sliced sprite (index = row * 16 + column on the sheet)
//   - Assets/Level3/Tiles/Field Palette.prefab   Tile Palette with a 1.125 cell, laid out like the sheet
//   - Assets/Scenes/Level3.unity                 camera / light / HUD copied from Level 2, Grid + 4 tilemaps,
//                                                starter layout, Foxy, enemies, cherries and gems; added to Build Settings
//   - Environment/Background                     the 6 sunset-bg layers with parallax (ParallaxBackground)
// Run from the menu:  Fox Memory > Create Level 3 Scene   (asks before replacing an existing Level3.unity;
// existing tiles and palette are reused, never overwritten)
//                     Fox Memory > Add Level 3 Background (only rebuilds the background in the existing Level3.unity)

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class Level3SceneSetup
{
    const string ScenePath = "Assets/Scenes/Level3.unity";
    const string TemplateScene = "Assets/Scenes/Level2.unity";
    const string SheetPath = "Assets/FieldPlatform/Tilemap/tilemap.png";
    const string TileDir = "Assets/Level3/Tiles";
    const string PaletteName = "Field Palette";
    const string PrefabDir = "Assets/Prefab/";

    const int PPU = 16, TilePx = 18, SheetColumns = 16, SheetRows = 7, SheetSpacing = 1;
    const float Cell = TilePx / (float)PPU;   // 1.125 world units per Field tile
    static readonly Color Sky = new Color32(238, 182, 126, 255);   // sky colour of the Field pack's sample

    // Sorting orders (same scale as Level 2: background -100, scenery -40, tiles 0, items 10, enemies 15, Foxy 20)
    const int OrderDecorBack = -40, OrderGround = 0, OrderPlatforms = 0, OrderDecorFront = 30;

    // ------------------------------------------------------------ Field sheet tile indices (row * 16 + column)
    // Ground 3x3 block, 1-wide column, 1-tall strip and single block (picked automatically from neighbours).
    const int G_TL = 17, G_T = 18, G_TR = 19, G_L = 33, G_C = 34, G_R = 35, G_BL = 49, G_B = 50, G_BR = 51;
    const int G_ColTop = 16, G_ColMid = 32, G_ColBot = 48, G_Single = 0, G_StripL = 1, G_StripM = 2, G_StripR = 3;
    // Tree canopy: 1-tall strip (used as platforms) and 3x3 (decoration; bottom middle has the trunk opening).
    const int Canopy_L = 61, Canopy_M = 62, Canopy_R = 63;
    static readonly int[,] BigCanopy = { { 13, 14, 15 }, { 29, 30, 31 }, { 45, 77, 47 } };   // top row first
    const int Trunk = 92, TrunkRoots = 109;
    // Props / plants (all sit on the bottom of their tile).
    const int Pumpkin = 4, JackOLantern = 5, HayBale = 6, HayBaleL = 7, HayBaleR = 8, HayStack = 11;
    const int SunflowerHead = 20, SunflowerStem = 36, ShovelTop = 21, ShovelBottom = 37, WateringCan = 26, Bucket = 27;
    static readonly int[] GardenBed = { 38, 39, 40, 41 };
    static readonly int[] Crops = { 56, 57, 59, 72, 73, 75, 88, 89, 91, 104, 107 };
    static readonly int[] Wheat = { 58, 74, 90, 105, 106 };
    static readonly int[,] Greenhouse = { { 68, 69, 70, 71 }, { 84, 85, 86, 87 }, { 100, 101, 102, 103 } };   // top row first

    // ------------------------------------------------------------ layout (in tiles; x = column, row 0 = bottom)
    // Level 2 is 350 units long (ground columns 0..349 on its 1-unit grid); Level 3 is 30 units longer:
    // 338 tiles x 1.125 = 380.25 units.
    const int Width = 338;
    // Ground: (first column, last column, height in tiles). Gaps between pieces are pits: 3 tiles wide,
    // or 4 wide with a small stepping platform in the middle.
    static readonly (int x0, int x1, int h)[] GroundPieces =
    {
        (0, 27, 3),
        (31, 36, 3), (37, 42, 5), (43, 48, 3),
        (52, 60, 3), (61, 64, 4), (65, 75, 3),
        (80, 92, 3), (93, 98, 5), (99, 104, 4), (105, 112, 3),
        (116, 130, 3), (131, 136, 5), (137, 150, 3),
        (154, 166, 3), (167, 170, 4), (171, 176, 5), (177, 188, 3),
        (193, 206, 3), (207, 214, 5), (215, 226, 3),
        (230, 244, 3), (245, 250, 4), (251, 262, 3),
        (266, 280, 3), (281, 288, 5), (289, 300, 3),
        (304, 337, 3),
    };
    // Floating platforms. Tree = canopy strip on a trunk down to the ground; Dirt = floating 1-tall dirt strip.
    // Each one is at most 3 tiles above where you jump from (Foxy's jumpHeight 3.6 units = 3.2 Field tiles).
    enum Kind { Tree, Dirt }
    static readonly (int x0, int x1, int row, Kind kind)[] PlatformPieces =
    {
        (8, 10, 5, Kind.Tree), (14, 16, 8, Kind.Dirt),
        (39, 41, 7, Kind.Tree),
        (55, 57, 5, Kind.Tree), (68, 70, 5, Kind.Dirt),
        (77, 78, 4, Kind.Dirt),                                   // stepping stone in the 4-wide pit
        (85, 87, 5, Kind.Tree), (95, 97, 7, Kind.Dirt),
        (108, 110, 5, Kind.Tree),
        (122, 124, 5, Kind.Tree), (127, 129, 8, Kind.Dirt),
        (142, 144, 5, Kind.Dirt),
        (158, 160, 5, Kind.Tree), (173, 175, 7, Kind.Tree),
        (190, 191, 4, Kind.Dirt),                                 // stepping stone in the 4-wide pit
        (198, 200, 5, Kind.Tree), (203, 205, 8, Kind.Dirt),
        (210, 212, 7, Kind.Tree), (220, 222, 5, Kind.Dirt),
        (235, 237, 5, Kind.Tree), (247, 249, 6, Kind.Dirt),
        (256, 258, 5, Kind.Tree),
        (270, 272, 5, Kind.Tree), (275, 277, 8, Kind.Dirt),
        (284, 286, 7, Kind.Tree), (294, 296, 5, Kind.Dirt),
        (310, 312, 5, Kind.Tree), (315, 317, 8, Kind.Dirt),
    };
    // Trunk column of each decorative 3x3 tree (scenery only; canopies kept clear of the platforms above).
    static readonly int[] BigTrees = { 22, 47, 63, 90, 103, 134, 147, 163, 183, 218, 241, 260, 292, 328 };
    static readonly int[] Greenhouses = { 71, 251, 322 };   // left column of each greenhouse (4 wide, 3 tall)
    static readonly int[] GardenBeds = { 11, 139, 232 };    // left column of each garden bed (4 wide)
    const int DecorSeed = 3;                                // same seed = same crops / flowers every run

    static int[] heights;   // ground height per column (0 = pit)

    [MenuItem("Fox Memory/Create Level 3 Scene")]
    static void RunFromMenu() => Run(true);

    public static bool Run(bool interactive)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Level3] Exit Play Mode first."); return false; }

        // ------------------------------------------------------------ 1. confirm, save the open scene
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
        {
            if (!interactive || !EditorUtility.DisplayDialog("Create Level 3 Scene",
                    $"{ScenePath} already exists. Replace it with a freshly generated Level 3?\n\n" +
                    "Everything you changed in it will be lost.", "Replace", "Cancel"))
            {
                Debug.Log("[Level3] Level3.unity already exists; nothing changed.");
                return false;
            }
        }
        if (interactive) { if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false; }
        else if (SceneManager.GetActiveScene().isDirty) { Debug.LogError("[Level3] Save the open scene first."); return false; }

        // ------------------------------------------------------------ 2. sheet import + tiles + palette
        var tiles = LoadOrCreateTiles();
        if (tiles == null) return false;
        CreatePalette(tiles);

        // ------------------------------------------------------------ 3. new scene
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) { Debug.LogError("[Level3] Could not save " + ScenePath); return false; }
        CopyFromLevel2(scene, "Main Camera", "Global Light 2D", "HUD");

        // Opening / closing scenes unloads assets nothing in a scene uses yet - including the Tile assets above -
        // so load them again right before painting (painting a destroyed Tile silently leaves the cell empty).
        tiles = LoadOrCreateTiles();
        if (tiles == null || tiles.Any(t => !t)) { Debug.LogError("[Level3] Could not reload the Field tiles."); return false; }

        BuildHeights();
        var env = new GameObject("Environment");
        var gridGo = new GameObject("Grid", typeof(Grid));
        gridGo.transform.SetParent(env.transform, false);
        gridGo.GetComponent<Grid>().cellSize = new Vector3(Cell, Cell, 0f);

        var decorBack = MakeTilemap(gridGo.transform, "Decor Back", OrderDecorBack);
        var ground = MakeTilemap(gridGo.transform, "Ground", OrderGround);
        var platforms = MakeTilemap(gridGo.transform, "Platforms", OrderPlatforms);
        var decorFront = MakeTilemap(gridGo.transform, "Decor Front", OrderDecorFront);

        PaintGround(ground, tiles);
        PaintPlatforms(platforms, decorBack, tiles);
        PaintDecoration(decorBack, decorFront, tiles);

        // ------------------------------------------------------------ 4. Foxy, enemies, collectibles (sprites only)
        var foxy = PlaceCharacters(scene);
        SetupCamera(foxy);
        if (!BuildBackground(scene)) Debug.LogWarning("[Level3] Level 3 was made without the sunset background (see the error above).");

        // ------------------------------------------------------------ 5. save + build settings
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) { Debug.LogError("[Level3] Could not save " + ScenePath); return false; }
        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Level3] Created {ScenePath}: {Width} x {Width * Cell:0.###} units wide, grid cell {Cell}, " +
                  $"palette '{PaletteName}' in {TileDir}. Layout only - no colliders or animation yet.");
        return true;
    }

    // ================================================================ sunset parallax background
    // FieldPlatform/sunset-bg/1..6.png: 576x324 px layers, 1 = sky (farthest) .. 6 = nearest clouds.
    // At 16 PPU (like everything else) one layer is 36 x 20.25 units, taller than the 13.5-unit view.
    // Each layer is a row of copies across the whole level; every other copy is mirrored so the edges always join.
    // ParallaxBackground moves the layers with the camera at runtime: the sky almost follows the camera,
    // near clouds drift past faster. In the editor (not playing) the layers just sit in place.
    const string BackgroundDir = "Assets/FieldPlatform/sunset-bg";
    static readonly float[] ParallaxFactors = { 0.97f, 0.9f, 0.8f, 0.65f, 0.5f, 0.35f };   // layer 1 .. 6
    const int OrderBackground = -100;                                                       // layer 1; layer 6 = -95
    const float BackgroundMargin = 24f;                                                     // extra width on both ends
    static readonly Color SunsetSky = new Color32(138, 134, 135, 255);                     // top colour of layer 1

    [MenuItem("Fox Memory/Add Level 3 Background")]
    static void BackgroundFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Level3] Exit Play Mode first."); return; }
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) { Debug.LogError("[Level3] No Level3.unity yet: run 'Create Level 3 Scene' first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var scene = SceneManager.GetActiveScene();
        if (!BuildBackground(scene)) return;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Level3] Sunset background added to Level 3 (Environment/Background).");
    }

    /// Replaces Environment/Background in the scene with the 6 sunset layers + ParallaxBackground.
    static bool BuildBackground(Scene scene)
    {
        var sprites = new Sprite[ParallaxFactors.Length];
        for (int i = 0; i < sprites.Length; i++)
        {
            string path = $"{BackgroundDir}/{i + 1}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer)
            {
                Debug.LogError($"[Level3] {path} isn't imported. The folder must be named exactly 'sunset-bg' (no space at the end); " +
                               "switch to Unity so it imports, then run 'Fox Memory > Add Level 3 Background'.");
                return false;
            }
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteAlignment = (int)SpriteAlignment.Center;   // mirrored copies flip in place
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spritePixelsPerUnit = PPU;
            settings.filterMode = FilterMode.Point;
            settings.mipmapEnabled = false;
            settings.wrapMode = TextureWrapMode.Clamp;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprites[i]) { Debug.LogError("[Level3] No sprite in " + path); return false; }
        }

        var env = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Environment") ?? new GameObject("Environment");
        var old = env.transform.Find("Background");
        if (old) Object.DestroyImmediate(old.gameObject);
        var bg = new GameObject("Background");
        bg.transform.SetParent(env.transform, false);
        bg.transform.SetAsFirstSibling();

        var cam = Camera.main ? Camera.main : Object.FindAnyObjectByType<Camera>();
        var parallax = bg.AddComponent<ParallaxBackground>();
        parallax.targetCamera = cam;
        // Layers sit exactly as placed when the camera is where the level starts (bottom-left of the level).
        parallax.referencePoint = cam ? (Vector2)cam.transform.position : Vector2.zero;
        parallax.pixelsPerUnit = PPU;

        float w = sprites[0].rect.width / PPU, h = sprites[0].rect.height / PPU;   // 36 x 20.25 units
        float left = -BackgroundMargin;
        int copies = Mathf.CeilToInt((Width * Cell + 2f * BackgroundMargin) / w);
        var layers = new ParallaxBackground.Layer[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
        {
            var layer = new GameObject($"Layer {i + 1}");
            layer.transform.SetParent(bg.transform, false);
            for (int k = 0; k < copies; k++)
            {
                var go = new GameObject($"Layer {i + 1} ({k + 1})");
                go.transform.SetParent(layer.transform, false);
                go.transform.localPosition = new Vector3(left + k * w + w * 0.5f, h * 0.5f, 0f);   // bottom of the layer at y = 0
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprites[i];
                sr.flipX = k % 2 == 1;
                sr.sortingOrder = OrderBackground + i;
            }
            layers[i] = new ParallaxBackground.Layer { transform = layer.transform, factor = ParallaxFactors[i] };
        }
        parallax.layers = layers;

        if (cam)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SunsetSky;   // matches the top of the sky, in case anything ever shows past it
            EditorUtility.SetDirty(cam);
        }
        EditorUtility.SetDirty(bg);
        SetCameraTopToBackground(scene);
        return true;
    }

    [MenuItem("Fox Memory/Set Level 3 Camera Top To Background")]
    static void CameraTopFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Level3] Exit Play Mode first."); return; }
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) { Debug.LogError("[Level3] No Level3.unity yet."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var scene = SceneManager.GetActiveScene();
        if (!SetCameraTopToBackground(scene)) return;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// Level 3 only: the camera's top limit (and the invisible ceiling, when Walls At Limits is on) is the top of the
    /// sunset background, measured from the background in the scene (20.25 units: 324 px at 16 PPU, bottom at y = 0).
    /// Extend Top Over Tiles is switched off so the view can never rise above the background.
    static bool SetCameraTopToBackground(Scene scene)
    {
        var env = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Environment");
        var bg = env ? env.transform.Find("Background") : null;
        var renderers = bg ? bg.GetComponentsInChildren<SpriteRenderer>(true) : new SpriteRenderer[0];
        if (renderers.Length == 0) { Debug.LogError("[Level3] No Environment/Background sprites to measure; run 'Add Level 3 Background' first."); return false; }
        float top = renderers.Max(r => r.bounds.max.y);

        var cam = Camera.main ? Camera.main : Object.FindAnyObjectByType<Camera>();
        var follow = cam ? cam.GetComponent<CameraFollow2D>() : null;
        if (!follow) { Debug.LogError("[Level3] No CameraFollow2D on the camera."); return false; }
        Undo.RecordObject(follow, "Set Level 3 camera top");
        follow.maxTop = top;
        follow.extendTopOverTiles = false;
        EditorUtility.SetDirty(follow);
        Debug.Log($"[Level3] Camera top limit = top of the background: {top:0.###} units" +
                  (follow.wallsAtLimits ? " (the invisible ceiling is there too)." : "."));
        return true;
    }

    // ================================================================ tiles
    /// Checks the sheet's import settings, then returns one Tile per sheet cell (index = row * 16 + column).
    static Tile[] LoadOrCreateTiles()
    {
        var importer = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (!importer) { Debug.LogError("[Level3] Missing " + SheetPath); return null; }
        if (importer.spritePixelsPerUnit != PPU || importer.filterMode != FilterMode.Point ||
            importer.textureCompression != TextureImporterCompression.Uncompressed || importer.mipmapEnabled)
        {
            importer.spritePixelsPerUnit = PPU;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            Debug.Log($"[Level3] Fixed {SheetPath} import: {PPU} PPU, Point filter, no compression.");
        }

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
        var sprites = new Sprite[SheetColumns * SheetRows];
        foreach (var s in AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>())
        {
            var r = s.rect;
            if (Mathf.RoundToInt(r.width) != TilePx || Mathf.RoundToInt(r.height) != TilePx) continue;
            int col = Mathf.RoundToInt(r.x) / (TilePx + SheetSpacing);
            int row = (tex.height - Mathf.RoundToInt(r.y) - TilePx) / (TilePx + SheetSpacing);   // sprite rects start at the bottom
            if (col < SheetColumns && row < SheetRows) sprites[row * SheetColumns + col] = s;
        }
        int missing = sprites.Count(s => !s);
        if (missing > 0)
        {
            Debug.LogError($"[Level3] {SheetPath} is missing {missing} of {sprites.Length} 18x18 sprites. Slice it in the Sprite Editor: " +
                           "Grid By Cell Size, 18 x 18, offset 0, padding 1 x 1, then run this again.");
            return null;
        }

        EnsureFolder(TileDir);
        var tiles = new Tile[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
        {
            string path = $"{TileDir}/field_{i:000}.asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (!tile)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = sprites[i];
                tile.colliderType = Tile.ColliderType.Sprite;   // only matters once a tilemap gets a collider
                AssetDatabase.CreateAsset(tile, path);
            }
            tiles[i] = tile;
        }
        AssetDatabase.SaveAssets();
        return tiles;
    }

    /// Tile Palette with a 1.125 cell (so tiles don't overlap in the palette window), laid out like the sheet.
    static void CreatePalette(Tile[] tiles)
    {
        string path = $"{TileDir}/{PaletteName}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path)) return;   // keep the user's palette as it is
        var created = GridPaletteUtility.CreateNewPalette(TileDir, PaletteName, GridLayout.CellLayout.Rectangle,
            GridPalette.CellSizing.Manual, new Vector3(Cell, Cell, 0f), GridLayout.CellSwizzle.XYZ);
        if (!created) { Debug.LogWarning("[Level3] Could not create the tile palette (the level is still built)."); return; }
        path = AssetDatabase.GetAssetPath(created);

        var root = PrefabUtility.LoadPrefabContents(path);
        var tm = root.GetComponentInChildren<Tilemap>();
        if (tm)
        {
            for (int i = 0; i < tiles.Length; i++)
                tm.SetTile(new Vector3Int(i % SheetColumns, -(i / SheetColumns), 0), tiles[i]);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("[Level3] Created tile palette " + path);
    }

    // ================================================================ scene pieces
    /// Copies root objects (camera with Pixel Perfect Camera + follow script, global light, HUD) from Level 2.
    static void CopyFromLevel2(Scene target, params string[] names)
    {
        var tpl = EditorSceneManager.OpenScene(TemplateScene, OpenSceneMode.Additive);
        var copies = new List<GameObject>();
        foreach (var n in names)
        {
            var src = tpl.GetRootGameObjects().FirstOrDefault(g => g.name == n);
            if (!src) { Debug.LogWarning($"[Level3] '{n}' not found in Level 2; add it by hand."); continue; }
            // Copy it switched off, so two Global Light 2Ds are never on at once (URP logs an error for that).
            bool wasActive = src.activeSelf;
            src.SetActive(false);
            var copy = Object.Instantiate(src);
            src.SetActive(wasActive);   // Level 2 is closed without saving anyway
            copy.name = n;
            SceneManager.MoveGameObjectToScene(copy, target);
            if (wasActive) copies.Add(copy);
        }
        EditorSceneManager.CloseScene(tpl, true);
        foreach (var c in copies) c.SetActive(true);
        SceneManager.SetActiveScene(target);
    }

    static Tilemap MakeTilemap(Transform grid, string name, int order)
    {
        var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
        go.transform.SetParent(grid, false);
        go.GetComponent<TilemapRenderer>().sortingOrder = order;
        return go.GetComponent<Tilemap>();
    }

    static void BuildHeights()
    {
        heights = new int[Width];
        foreach (var (x0, x1, h) in GroundPieces)
            for (int x = x0; x <= x1; x++) heights[x] = h;
    }

    static int Height(int x) => heights[Mathf.Clamp(x, 0, Width - 1)];   // past the level's ends = same as the end column

    static void PaintGround(Tilemap tm, Tile[] t)
    {
        bool Filled(int x, int y) => y >= 0 && y < Height(x);
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < heights[x]; y++)
                tm.SetTile(new Vector3Int(x, y, 0), t[AutoTile(Filled, x, y, bottomContinues: true)]);
    }

    /// Picks the ground piece from which neighbours are filled (outline on every open side).
    static int AutoTile(System.Func<int, int, bool> filled, int x, int y, bool bottomContinues)
    {
        bool up = filled(x, y + 1), down = filled(x, y - 1) || (bottomContinues && y == 0);
        bool l = filled(x - 1, y), r = filled(x + 1, y);
        int Pick(int both, int left, int right, int mid) => !l && !r ? both : !l ? left : !r ? right : mid;
        if (!up && !down) return Pick(G_Single, G_StripL, G_StripR, G_StripM);
        if (!up) return Pick(G_ColTop, G_TL, G_TR, G_T);
        if (!down) return Pick(G_ColBot, G_BL, G_BR, G_B);
        return Pick(G_ColMid, G_L, G_R, G_C);
    }

    static void PaintPlatforms(Tilemap platforms, Tilemap decorBack, Tile[] t)
    {
        foreach (var (x0, x1, row, kind) in PlatformPieces)
        {
            for (int x = x0; x <= x1; x++)
            {
                int idx = kind == Kind.Dirt
                    ? (x == x0 && x == x1 ? G_Single : x == x0 ? G_StripL : x == x1 ? G_StripR : G_StripM)
                    : (x == x0 ? Canopy_L : x == x1 ? Canopy_R : Canopy_M);
                platforms.SetTile(new Vector3Int(x, row, 0), t[idx]);
            }
            if (kind == Kind.Tree) PaintTrunk(decorBack, t, (x0 + x1) / 2, Height((x0 + x1) / 2), row - 1);
        }
    }

    static void PaintTrunk(Tilemap tm, Tile[] t, int x, int fromRow, int toRow)
    {
        for (int y = fromRow; y <= toRow; y++)
            tm.SetTile(new Vector3Int(x, y, 0), t[y == fromRow ? TrunkRoots : Trunk]);
    }

    static void PaintDecoration(Tilemap back, Tilemap front, Tile[] t)
    {
        var used = new HashSet<int>();   // columns that already have something standing on the ground
        foreach (var (x0, x1, _, kind) in PlatformPieces) if (kind == Kind.Tree) used.Add((x0 + x1) / 2);

        // Big decorative trees: 4-tile trunk, 3x3 canopy (behind everything, not walkable).
        foreach (int cx in BigTrees)
        {
            int h = Height(cx);
            PaintTrunk(back, t, cx, h, h + 3);
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    back.SetTile(new Vector3Int(cx - 1 + c, h + 6 - r, 0), t[BigCanopy[r, c]]);
            used.Add(cx);
        }

        // Greenhouses.
        foreach (int gx in Greenhouses)
        {
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                    back.SetTile(new Vector3Int(gx + c, Height(gx) + 2 - r, 0), t[Greenhouse[r, c]]);
            for (int c = 0; c < 4; c++) used.Add(gx + c);
        }

        bool Free(int x) => x >= 0 && x < Width && heights[x] > 0 && !used.Contains(x);
        bool Flat(int x0, int x1) => Enumerable.Range(x0, x1 - x0 + 1).All(x => Free(x) && heights[x] == heights[x0]);
        void Put(int x, params int[] stackBottomUp)
        {
            if (!Free(x)) return;
            for (int i = 0; i < stackBottomUp.Length; i++)
                back.SetTile(new Vector3Int(x, heights[x] + i, 0), t[stackBottomUp[i]]);
            used.Add(x);
        }

        foreach (int gx in GardenBeds)
            if (Flat(gx, gx + GardenBed.Length - 1))
                for (int i = 0; i < GardenBed.Length; i++) Put(gx + i, GardenBed[i]);

        // Everything else: one thing every 2-5 columns, mostly crops, sometimes a bigger prop. A fixed seed
        // keeps the result the same on every run.
        var rng = new System.Random(DecorSeed);
        for (int x = 1; x < Width; x += rng.Next(2, 6))
        {
            if (!Free(x)) continue;
            int roll = rng.Next(100);
            if (roll < 55) Put(x, Crops[rng.Next(Crops.Length)]);
            else if (roll < 67) Put(x, SunflowerStem, SunflowerHead);
            else if (roll < 77) Put(x, rng.Next(4) == 0 ? JackOLantern : Pumpkin);
            else if (roll < 84) Put(x, rng.Next(2) == 0 ? HayBale : HayStack);
            else if (roll < 89 && Flat(x, x + 1)) { Put(x, HayBaleL); Put(x + 1, HayBaleR); }
            else if (roll < 93) Put(x, ShovelBottom, ShovelTop);
            else Put(x, rng.Next(2) == 0 ? WateringCan : Bucket);
        }

        // Wheat tufts in front of Foxy for depth, every 10-20 columns.
        for (int x = 6; x < Width; x += rng.Next(10, 21))
            if (heights[x] > 0)
                front.SetTile(new Vector3Int(x, heights[x], 0), t[Wheat[rng.Next(Wheat.Length)]]);
    }

    // ================================================================ characters (sprites only for now)
    static Transform Group(Scene scene, string root, string child = null)
    {
        var r = scene.GetRootGameObjects().FirstOrDefault(g => g.name == root) ?? new GameObject(root);
        if (child == null) return r.transform;
        var c = r.transform.Find(child);
        if (c) return c;
        var go = new GameObject(child);
        go.transform.SetParent(r.transform, false);
        return go.transform;
    }

    /// Plain sprite object looking like the prefab (same sprite, flip, sorting, scale) - no collider or animator.
    static GameObject SpriteLike(string prefabName, string name, Transform parent, Vector2 pos)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + prefabName + ".prefab");
        var src = prefab ? prefab.GetComponentInChildren<SpriteRenderer>(true) : null;
        if (!src) { Debug.LogWarning($"[Level3] No sprite found in {PrefabDir}{prefabName}.prefab; skipped {name}."); return null; }
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(Snap(pos.x), Snap(pos.y), 0f);
        go.transform.localScale = prefab.transform.localScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = src.sprite;
        sr.flipX = src.flipX;
        sr.color = src.color;
        sr.sharedMaterial = src.sharedMaterial;
        sr.sortingLayerID = src.sortingLayerID;
        sr.sortingOrder = src.sortingOrder;
        return go;
    }

    static float Snap(float v) => Mathf.Round(v * PPU) / PPU;   // whole pixels
    static float ColX(float col) => (col + 0.5f) * Cell;          // centre of a column
    static float Surface(int col) => Height(col) * Cell;          // top of the ground in that column

    static GameObject PlaceCharacters(Scene scene)
    {
        // Foxy, Opossum, Frog and Eagle sprites have their pivot at the feet, so y = the surface they stand on.
        var foxy = SpriteLike("Foxy", "Foxy", Group(scene, "Player"), new Vector2(ColX(3), Surface(3)));

        var opossums = Group(scene, "Enemies", "Opossums");
        int n = 0;
        foreach (int x in new[] { 18, 58, 88, 140, 180, 223, 270, 316 })
            SpriteLike("Opossum", $"Opossum {++n}", opossums, new Vector2(ColX(x), Surface(x)));
        var frogs = Group(scene, "Enemies", "Frogs");
        n = 0;
        foreach (int x in new[] { 34, 100, 163, 213, 258, 298 })
            SpriteLike("Frog", $"Frog {++n}", frogs, new Vector2(ColX(x), Surface(x)));
        var eagles = Group(scene, "Enemies", "Eagles");   // one over most pits, at slightly different heights
        n = 0;
        foreach (var (x, y) in new[] { (29, 8.5f), (114, 9f), (152, 8.25f), (228, 9.25f), (264, 8.5f), (302, 9f) })
            SpriteLike("Eagle", $"Eagle {++n}", eagles, new Vector2(ColX(x), y));

        // Cherries and gems have a centred pivot, so they float a little above what they're placed over.
        // Spread out: mostly single, a few pairs, one over some pits as a jump reward.
        const float AboveGround = 0.75f, OverPit = 2.5f, AbovePlatform = 0.6f;
        var cherries = Group(scene, "Collectibles", "Cherries");
        var cherryPos = new List<Vector2>();
        foreach (int x in new[] { 20, 38, 44, 45, 66, 83, 96, 120, 132, 156, 174, 186, 187, 196, 208, 240, 282, 292, 320 })
            cherryPos.Add(new Vector2(ColX(x), Surface(x) + AboveGround));
        foreach (int x in new[] { 29, 114, 152, 228, 302 })   // over pits (ground on both sides is 3 tiles high)
            cherryPos.Add(new Vector2(ColX(x), 3 * Cell + OverPit));
        cherryPos.Add(new Vector2(ColX(77.5f), 5 * Cell + AboveGround));   // above the first stepping stone
        n = 0;
        foreach (var p in cherryPos) SpriteLike("Cherry", $"Cherry {++n}", cherries, p);

        // Gems: one in the middle of each of the 28 platforms, but two (one on each end) on two of the
        // highest dirt platforms - 30 in all.
        var gems = Group(scene, "Collectibles", "Gems");
        var pairPlatforms = new HashSet<int> { 127, 275 };   // x0 of the platforms that get two gems
        n = 0;
        foreach (var (x0, x1, row, _) in PlatformPieces)
        {
            float y = (row + 1) * Cell + AbovePlatform;
            if (pairPlatforms.Contains(x0))
            {
                SpriteLike("Gem", $"Gem {++n}", gems, new Vector2(ColX(x0), y));
                SpriteLike("Gem", $"Gem {++n}", gems, new Vector2(ColX(x1), y));
            }
            else SpriteLike("Gem", $"Gem {++n}", gems, new Vector2(ColX((x0 + x1) / 2f), y));
        }
        if (cherryPos.Count != 25 || n != 30)
            Debug.LogWarning($"[Level3] Placed {cherryPos.Count} cherries and {n} gems (expected 25 and 30).");
        return foxy;
    }

    static void SetupCamera(GameObject foxy)
    {
        var cam = Object.FindAnyObjectByType<Camera>();
        if (!cam) { Debug.LogWarning("[Level3] No camera (Level 2's Main Camera wasn't copied)."); return; }
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Sky;
        var follow = cam.GetComponent<CameraFollow2D>();
        if (follow)
        {
            follow.target = foxy ? foxy.transform : null;
            follow.limitToBackground = null;   // Level 3 has no background sprite yet; the sky is the camera colour
            follow.minBottom = 0f;             // bottom of the ground
            follow.maxTop = 14 * Cell;         // 14 tiles: room above the highest platform (row 9)
        }
        float halfW = cam.orthographicSize * cam.aspect;
        float x = foxy ? Mathf.Max(foxy.transform.position.x, halfW) : halfW;
        cam.transform.position = new Vector3(x, cam.orthographicSize, -10f);
        EditorUtility.SetDirty(cam.gameObject);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
