using System.Linq;
using UnityEditor;
using UnityEngine;

/// Fox Memory > Create Memory Item Prefabs
/// Imports the 20 px rose / puzzle / watering-can / hourglass sprites and their effect sprites as pixel art
/// (16 PPU, Point, no compression), then builds Assets/Prefab/Rose, Puzzle, WateringCan and Hourglass:
/// a trigger pickup (Collectible type Memory) with a bobbing, glowing, twinkling PickupHighlight.
/// The hourglass also gets a SpriteLoop playing its 12 falling-sand frames.
/// Safe to run again: it rebuilds the three prefabs.
public static class MemoryItemSetup
{
    const string Dir = "Assets/misc";
    const string FxDir = "Assets/misc/fx";

    const int HourglassFrames = 12;

    // icon sprite, glow sprite, prefab name, animation frame count (0 = still image; frames are icon_0..icon_N-1)
    static readonly (string icon, string glow, string prefab, int frames)[] Items =
    {
        ($"{Dir}/rose_20.png", $"{FxDir}/rose_20_glow.png", "Rose", 0),
        ($"{Dir}/puzzle_20.png", $"{FxDir}/puzzle_20_glow.png", "Puzzle", 0),
        ($"{Dir}/watering-can_20.png", $"{FxDir}/watering-can_20_glow.png", "WateringCan", 0),
        ($"{Dir}/hourglass/hourglass", $"{FxDir}/hourglass_glow.png", "Hourglass", HourglassFrames),
    };

    static string FramePath(string icon, int i) => $"{icon}_{i}.png";

    [MenuItem("Fox Memory/Create Memory Item Prefabs")]
    public static void Run() => Run(false);

    /// onlyMissing: build only the prefabs that don't exist yet (keeps any edits made to existing ones).
    public static void Run(bool onlyMissing)
    {
        foreach (var (icon, glowPath, _, frames) in Items)
        {
            if (frames == 0) ImportPixelSprite(icon);
            else for (int i = 0; i < frames; i++) ImportPixelSprite(FramePath(icon, i));
            ImportPixelSprite(glowPath);
        }
        for (int i = 0; i < 4; i++) ImportPixelSprite($"{FxDir}/sparkle_{i}.png");

        var sparkles = Enumerable.Range(0, 4)
            .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"{FxDir}/sparkle_{i}.png")).ToArray();
        var gem = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Gem.prefab");
        var gemPickup = gem ? gem.GetComponent<Collectible>() : null;
        int order = gem && gem.GetComponent<SpriteRenderer>() ? gem.GetComponent<SpriteRenderer>().sortingOrder : 10;

        foreach (var (iconPath, glowPath, prefabName, frameCount) in Items)
        {
            if (onlyMissing && AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefab/{prefabName}.prefab")) continue;
            var frames = Enumerable.Range(0, frameCount)
                .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>(FramePath(iconPath, i))).ToArray();
            var icon = frameCount > 0 ? frames[0] : AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            var glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(glowPath);
            if (!icon || !glowSprite || sparkles.Any(s => !s) || frames.Any(f => !f))
            {
                Debug.LogError($"Memory items: missing sprites for {prefabName}, nothing created.");
                return;
            }

            var root = new GameObject(prefabName);
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = icon;
            sr.sortingOrder = order;

            if (frameCount > 0)
            {
                var loop = root.AddComponent<SpriteLoop>();
                loop.frames = frames;
                loop.fps = 6f;
            }

            var col = root.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.55f;

            var pickup = root.AddComponent<Collectible>();
            pickup.type = CollectibleType.Memory;
            if (gemPickup)
            {
                pickup.pickupFx = gemPickup.pickupFx;
                pickup.pickupFxFps = gemPickup.pickupFxFps;
            }

            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(root.transform, false);
            var glow = glowGo.AddComponent<SpriteRenderer>();
            glow.sprite = glowSprite;
            glow.sortingOrder = order - 1;

            var sparkleGo = new GameObject("Twinkle");
            sparkleGo.transform.SetParent(root.transform, false);
            var sparkle = sparkleGo.AddComponent<SpriteRenderer>();
            sparkle.sprite = sparkles[0];
            sparkle.sortingOrder = order + 1;
            sparkle.enabled = false;

            var fx = root.AddComponent<PickupHighlight>();
            fx.glow = glow;
            fx.sparkle = sparkle;
            fx.sparkleFrames = sparkles;

            string path = $"Assets/Prefab/{prefabName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Debug.Log($"Memory items: saved {path}");
        }
        AssetDatabase.SaveAssets();
    }

    static void ImportPixelSprite(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!ti) { Debug.LogError($"Memory items: {path} not found."); return; }
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = 16f;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        ti.SetTextureSettings(settings);
        ti.SaveAndReimport();
    }
}
