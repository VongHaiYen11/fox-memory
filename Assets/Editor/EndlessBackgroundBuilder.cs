// Builds the three Endless Mode zone backgrounds from the campaign levels' own backgrounds (READ-ONLY: each level
// is opened next to an empty scene, its Environment/Background is copied, and the level is closed without saving).
//   Sunny Land (Level 1): "Sky & Sea" (a tiled sprite) and the far and near jungle hills, fixed in the world like in
//                         Level 1; the sky repeats every 48 units, the hills every 110.
//   Forest     (Level 2): the tiled forest picture, fixed in the world like in Level 2.
//   Field      (Level 3): the 6 sunset layers with Level 3's own sideways parallax factors, repeating every 36 units.
// Nothing follows the camera up and down: when Foxy jumps, the camera moves up and shows the upper part of the
// picture. The Sunny sky and the forest picture are shorter than the view can reach, so each gets a "top fill" above
// it up to y 30: a plain band in the most common colour of the picture's own top row (sky cyan / forest green), so
// the picture seems to go on. The top of each background is stored (ZoneBackground.top); the camera never looks above it.
// Sunny Land's sky ends at y 3.9 and the jungle hills below it have gaps: a "green fill" in the far hills' own colour
// (with their tint) goes behind the hills, from the sky's bottom edge down to y -12, so nothing blank shows there.
// Every layer is cut to one repeating period and repeated forever by ZoneBackground. Sorting orders are moved 100
// lower (-200 .. -190) so a background is always behind every chunk (Level 2's far trees are at -90).
// It also adds / refreshes the "Endless Backgrounds" object in Assets/Scenes/Endless.unity (if that scene exists).
// Run from the menu:  Fox Memory > Endless > 5. Build Zone Backgrounds   (safe to run again)

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EndlessBackgroundBuilder
{
    public const string Dir = EndlessChunkBuilder.RootDir + "/Backgrounds";
    const string ShaderName = "Fox Memory/Endless Background Fade";
    const string MaterialPath = Dir + "/BackgroundFade.mat";
    const string EndlessScene = "Assets/Scenes/Endless.unity";
    const float HillPeriod = 110f;                 // Level 1's hills: the stretch x 0-110 repeats
    const float CameraRestY = 7.03125f;            // typical camera height in the levels (where layers sit as authored)
    const int OrderShift = -100;
    const float FillTop = 30f;                     // top fills reach this high (the camera stops at 20.25)
    const float FillBottom = -12f;                 // the green fill under Sunny Land's sky reaches this low
    const string FillSpritePath = Dir + "/FillPixel.png";
    static readonly (EndlessZone zone, string scene)[] Sources =
    {
        (EndlessZone.SunnyLand, "Assets/Scenes/Level1.unity"),
        (EndlessZone.Forest, "Assets/Scenes/Level2.unity"),
        (EndlessZone.Field, "Assets/Scenes/Level3.unity"),
    };

    [MenuItem("Fox Memory/Endless/5. Build Zone Backgrounds", priority = 5)]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[EndlessBackgrounds] Exit Play Mode first."); return; }
        var shader = Shader.Find(ShaderName);
        if (!shader) { Debug.LogError($"[EndlessBackgrounds] Shader '{ShaderName}' not found ({Dir}/EndlessBackgroundFade.shader); let Unity import it first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string previous = SceneManager.GetActiveScene().path;

        EndlessChunkBuilder.EnsureFolder(EndlessChunkBuilder.RootDir);
        EndlessChunkBuilder.EnsureFolder(Dir);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!mat) { mat = new Material(shader) { name = "BackgroundFade" }; AssetDatabase.CreateAsset(mat, MaterialPath); }
        else if (mat.shader != shader) { mat.shader = shader; EditorUtility.SetDirty(mat); }

        var work = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var built = new List<ZoneBackground>();
        foreach (var (zone, path) in Sources)
        {
            var level = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(work);
            try
            {
                var bg = Build(zone, level, mat);
                if (!bg) continue;
                string prefabPath = $"{Dir}/{zone}Background.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(bg.gameObject, prefabPath);
                Object.DestroyImmediate(bg.gameObject);
                built.Add(prefab.GetComponent<ZoneBackground>());
                Debug.Log($"[EndlessBackgrounds] {zone}: {prefabPath}, top of the picture y {prefab.GetComponent<ZoneBackground>().top:0.##} ({string.Join(", ", prefab.GetComponent<ZoneBackground>().layers.Select(l => $"{l.name}: repeats every {l.period:0.##} u, parallax {l.factorX}/{l.factorY}"))})");
            }
            finally { EditorSceneManager.CloseScene(level, true); }
        }
        AssetDatabase.SaveAssets();

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EndlessScene))
        {
            var scene = EditorSceneManager.OpenScene(EndlessScene, OpenSceneMode.Single);
            if (AddTo(scene)) { EditorSceneManager.SaveScene(scene); Debug.Log($"[EndlessBackgrounds] Added the backgrounds to {EndlessScene}."); }
        }
        if (!string.IsNullOrEmpty(previous) && SceneManager.GetActiveScene().path != previous)
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        Debug.Log($"[EndlessBackgrounds] Done: {built.Count} zone backgrounds in {Dir}.");
    }

    /// Adds (or replaces) the "Endless Backgrounds" object in a scene with a ChunkSpawner.
    public static bool AddTo(Scene scene)
    {
        var prefabs = Sources.Select(s => AssetDatabase.LoadAssetAtPath<ZoneBackground>($"{Dir}/{s.zone}Background.prefab"))
                             .Where(p => p).ToList();
        var spawner = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ChunkSpawner>(true)).FirstOrDefault();
        if (prefabs.Count == 0 || !spawner) return false;
        foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "Endless Backgrounds")) Object.DestroyImmediate(old);
        var go = new GameObject("Endless Backgrounds");
        SceneManager.MoveGameObjectToScene(go, scene);
        var manager = go.AddComponent<EndlessBackgrounds>();
        manager.spawner = spawner;
        manager.viewCamera = spawner.viewCamera;
        manager.backgrounds = prefabs;
        EditorSceneManager.MarkSceneDirty(scene);
        return true;
    }

    // ================================================================ one zone
    static ZoneBackground Build(EndlessZone zone, Scene level, Material mat)
    {
        var env = level.GetRootGameObjects().FirstOrDefault(g => g.name == "Environment");
        var source = env ? env.transform.Find("Background") : null;
        if (!source) { Debug.LogError($"[EndlessBackgrounds] {level.path} has no Environment/Background."); return null; }

        var zb = new GameObject($"{zone}Background").AddComponent<ZoneBackground>();
        zb.zone = zone;
        zb.fadeMaterial = mat;
        zb.referencePoint = new Vector2(0f, CameraRestY);

        var parallax = source.GetComponent<ParallaxBackground>();
        if (parallax)
        {
            // Level 3: parallax layers, each a row of identical pictures side by side.
            zb.referencePoint = parallax.referencePoint;
            zb.pixelsPerUnit = parallax.pixelsPerUnit;
            foreach (var l in parallax.layers)
            {
                if (!l.transform) continue;
                float period = Spacing(l.transform);
                var nearest = l.transform.Cast<Transform>().OrderBy(c => Mathf.Abs(c.position.x - parallax.referencePoint.x)).FirstOrDefault();
                float windowStart = nearest ? nearest.position.x - period * 0.5f : 0f;
                AddWindowLayer(zb, l.transform, period, windowStart, l.factor, 0f);   // sideways parallax only
            }
        }
        else
        {
            // Levels 1 and 2: fixed backgrounds. Tiled pictures follow the camera up and down; groups of props repeat.
            if (source.GetComponent<SpriteRenderer>()) AddTiledLayer(zb, source.GetComponent<SpriteRenderer>());
            foreach (Transform child in source)
            {
                var sr = child.GetComponent<SpriteRenderer>();
                if (sr && sr.drawMode == SpriteDrawMode.Tiled) AddTiledLayer(zb, sr);
                else if (child.childCount > 0) AddWindowLayer(zb, child, HillPeriod, 0f, 0f, 0f);
                else if (sr) AddWindowLayer(zb, child, HillPeriod, 0f, 0f, 0f, single: true);
            }
            // Level 1: jungle-green behind the hills, under the sky (the hills alone leave gaps).
            var hills = source.Cast<Transform>().Where(c => c.childCount > 0 && c.GetComponentInChildren<SpriteRenderer>())
                              .OrderByDescending(c => c.name.ToLowerInvariant().Contains("far")).FirstOrDefault();
            var skyLayer = zb.layers.FirstOrDefault(l => l.content.GetComponentsInChildren<SpriteRenderer>().Any(r => r.drawMode == SpriteDrawMode.Tiled));
            if (hills && skyLayer != null)
                AddBottomFill(skyLayer, skyLayer.content.GetComponentsInChildren<SpriteRenderer>().First(r => r.drawMode == SpriteDrawMode.Tiled), hills);
        }
        var renderers = zb.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (var r in renderers) r.sortingOrder += OrderShift;
        zb.top = renderers.Length > 0 ? renderers.Max(r => r.bounds.max.y) : 20f;
        return zb;
    }

    /// A tiled picture made exactly 2 tiles wide, so copies side by side continue the pattern without a seam.
    static void AddTiledLayer(ZoneBackground zb, SpriteRenderer source)
    {
        float tileW = source.sprite.bounds.size.x;
        float scaleX = source.transform.lossyScale.x;
        float period = tileW * 2f * scaleX;
        var content = NewContent(zb, source.name);
        var copy = Object.Instantiate(source.gameObject);
        foreach (Transform c in copy.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(c.gameObject);
        foreach (var comp in copy.GetComponents<Component>())
            if (!(comp is Transform) && !(comp is SpriteRenderer)) Object.DestroyImmediate(comp);
        copy.name = source.name;
        var sr = copy.GetComponent<SpriteRenderer>();
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2(tileW * 2f, source.size.y);
        copy.transform.SetParent(content, false);
        copy.transform.localScale = source.transform.lossyScale;
        copy.transform.localPosition = new Vector3(period * 0.5f, source.transform.position.y, 0f);
        AddTopFill(content, source.sprite, sr, period);
        zb.layers.Add(new ZoneBackground.Layer { name = source.name, content = content, period = period, factorX = 0f, factorY = 0f });
    }

    /// A plain band above a picture, in the most common colour of the picture's top row, up to FillTop: the picture
    /// seems to continue upward, so the camera can look higher than the picture itself.
    static void AddTopFill(Transform content, Sprite sprite, SpriteRenderer picture, float period)
    {
        float top = picture.bounds.max.y;
        if (top >= FillTop) return;
        const float overlap = 1f / 16f;   // one pixel under the picture's top edge: no hairline gap
        var go = new GameObject(picture.name + " (top fill)");
        go.transform.SetParent(content, false);
        float h = FillTop - top + overlap;
        go.transform.localPosition = new Vector3(period * 0.5f, top - overlap + h * 0.5f, 0f);
        go.transform.localScale = new Vector3(period, h, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = FillSprite();
        sr.color = TopRowColor(sprite);
        sr.sortingLayerID = picture.sortingLayerID;
        sr.sortingOrder = picture.sortingOrder;
    }

    /// A plain band in the hills' own green (most common solid colour of their sprite, times their tint) from under the
    /// sky's bottom edge down to FillBottom, drawn behind the hills.
    static void AddBottomFill(ZoneBackground.Layer layer, SpriteRenderer sky, Transform hills)
    {
        float bottom = sky.bounds.min.y;
        if (bottom <= FillBottom) return;
        // The look most of these hills share (sprite + tint), e.g. Level 1's bluish far jungle.
        var hill = hills.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.sprite)
                        .GroupBy(r => (r.sprite, r.color)).OrderByDescending(g => g.Count()).First().First();
        const float overlap = 1f / 16f;
        var go = new GameObject(sky.name + " (green fill)");
        go.transform.SetParent(layer.content, false);
        float h = bottom - FillBottom + overlap;
        go.transform.localPosition = new Vector3(layer.period * 0.5f, FillBottom + h * 0.5f, 0f);
        go.transform.localScale = new Vector3(layer.period, h, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = FillSprite();
        sr.color = MostCommonSolidColor(hill.sprite) * hill.color;
        sr.sortingLayerID = hill.sortingLayerID;
        sr.sortingOrder = hills.GetComponentsInChildren<SpriteRenderer>(true).Min(r => r.sortingOrder) - 1;   // behind every hill
    }

    /// Most common fully opaque colour of a sprite (read from the PNG file).
    static Color MostCommonSolidColor(Sprite sprite)
    {
        var tex = new Texture2D(2, 2);
        try
        {
            if (!tex.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture)))) return new Color(0.2f, 0.45f, 0.3f);
            var r = sprite.rect;
            var counts = new Dictionary<Color32, int>();
            for (int y = Mathf.FloorToInt(r.yMin); y < Mathf.FloorToInt(r.yMax) && y < tex.height; y++)
                for (int x = Mathf.FloorToInt(r.xMin); x < Mathf.FloorToInt(r.xMax) && x < tex.width; x++)
                {
                    Color32 c = tex.GetPixel(x, y);
                    if (c.a < 250) continue;
                    counts[c] = counts.TryGetValue(c, out int n) ? n + 1 : 1;
                }
            return counts.Count == 0 ? new Color(0.2f, 0.45f, 0.3f) : (Color)counts.OrderByDescending(kv => kv.Value).First().Key;
        }
        finally { Object.DestroyImmediate(tex); }
    }

    /// Most common colour along the top pixel row of a sprite (read from the PNG file; the texture needn't be readable).
    static Color TopRowColor(Sprite sprite)
    {
        var tex = new Texture2D(2, 2);
        try
        {
            if (!tex.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture)))) return Color.white;
            var r = sprite.rect;
            int y = Mathf.Min(tex.height - 1, Mathf.FloorToInt(r.yMax) - 1);
            var counts = new Dictionary<Color32, int>();
            for (int x = Mathf.FloorToInt(r.xMin); x < Mathf.FloorToInt(r.xMax) && x < tex.width; x++)
            {
                Color32 c = tex.GetPixel(x, y);
                counts[c] = counts.TryGetValue(c, out int n) ? n + 1 : 1;
            }
            return counts.Count == 0 ? Color.white : (Color)counts.OrderByDescending(kv => kv.Value).First().Key;
        }
        finally { Object.DestroyImmediate(tex); }
    }

    /// A 4x4 white sprite (1 world unit) used for the top fills, made once in Assets/Endless/Backgrounds.
    static Sprite FillSprite()
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(FillSpritePath);
        if (sprite) return sprite;
        var tex = new Texture2D(4, 4);
        var white = new Color32[16];
        for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(white);
        System.IO.File.WriteAllBytes(FillSpritePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(FillSpritePath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(FillSpritePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 4f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(FillSpritePath);
    }

    /// The members of a group lying in [windowStart, windowStart + period): one repeat of the layer.
    static void AddWindowLayer(ZoneBackground zb, Transform group, float period, float windowStart, float fx, float fy, bool single = false)
    {
        var content = NewContent(zb, group.name);
        var members = single ? new List<Transform> { group } : group.Cast<Transform>().ToList();
        int copied = 0;
        foreach (var m in members)
        {
            float x = m.position.x;
            if (!single && (x < windowStart || x >= windowStart + period)) continue;
            var copy = Object.Instantiate(m.gameObject);
            copy.name = m.name;
            copy.transform.SetPositionAndRotation(new Vector3(x - windowStart, m.position.y, 0f), m.rotation);
            copy.transform.localScale = m.lossyScale;
            copy.transform.SetParent(content, true);
            copied++;
        }
        if (copied == 0) { Object.DestroyImmediate(content.parent.gameObject); return; }
        zb.layers.Add(new ZoneBackground.Layer { name = group.name, content = content, period = period, factorX = fx, factorY = fy });
    }

    static Transform NewContent(ZoneBackground zb, string name)
    {
        var layer = new GameObject(name).transform;
        layer.SetParent(zb.transform, false);
        var content = new GameObject(name + " (repeat)").transform;
        content.SetParent(layer, false);
        return content;
    }

    /// Distance between neighbouring pictures of a layer (Level 3: 36).
    static float Spacing(Transform group)
    {
        var xs = group.Cast<Transform>().Select(c => c.position.x).OrderBy(x => x).ToList();
        float best = float.MaxValue;
        for (int i = 1; i < xs.Count; i++) if (xs[i] - xs[i - 1] > 0.5f) best = Mathf.Min(best, xs[i] - xs[i - 1]);
        if (best < float.MaxValue) return best;
        var sr = group.GetComponentInChildren<SpriteRenderer>();
        return sr ? sr.bounds.size.x : 36f;
    }
}
