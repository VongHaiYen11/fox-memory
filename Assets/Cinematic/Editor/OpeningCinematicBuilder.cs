using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// Tools > Fox Memory > Build Opening Cinematic: (re)creates Assets/Cinematic/OpeningCinematic.unity from the
/// existing project art, puts it first in Build Settings, and prepares the song. Safe to run again.
/// It never touches the gameplay scenes.
public static class OpeningCinematicBuilder
{
    const string ScenePath = OpeningCinematic.ScenePath;
    const string SongSource = "Assets/somewhere-only-we-know.wav";
    const string SongPath = "Assets/Resources/Audio/Music/somewhere only we know.wav";

    [MenuItem("Tools/Fox Memory/Build Opening Cinematic")]
    public static void Build()
    {
        PrepareSong();
        PrepareNightSky();
        BuildScene();
        AddToBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log($"[Opening Cinematic] Built {ScenePath} (build index 0).");
    }

    /// The cinematic plays by itself only on the first launch; this makes the next launch count as the first.
    [MenuItem("Tools/Fox Memory/Reset Opening Cinematic (Show On Next Launch)")]
    public static void ResetSeen()
    {
        PlayerPrefs.DeleteKey(OpeningCinematic.SeenKey);
        PlayerPrefs.Save();
        Debug.Log("[Opening Cinematic] It will play on the next launch.");
    }

    /// The song lives in Resources/Audio/Music so GameAudio can play it by name; streamed, Vorbis.
    static void PrepareSong()
    {
        if (AssetDatabase.LoadAssetAtPath<AudioClip>(SongPath) == null &&
            AssetDatabase.LoadAssetAtPath<AudioClip>(SongSource) != null)
        {
            string error = AssetDatabase.MoveAsset(SongSource, SongPath);
            if (!string.IsNullOrEmpty(error)) Debug.LogError("[Opening Cinematic] Moving the song failed: " + error);
        }
        if (AssetImporter.GetAtPath(SongPath) is AudioImporter importer)
        {
            var settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.Streaming || settings.compressionFormat != AudioCompressionFormat.Vorbis)
            {
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }
        else Debug.LogWarning("[Opening Cinematic] Song not found at " + SongPath);
    }

    /// night-background was imported smoothed at 100 px per unit: make it crisp pixel art like the rest.
    static void PrepareNightSky()
    {
        foreach (var n in new[] { 1, 2, 3 })
        {
            if (!(AssetImporter.GetAtPath($"Assets/night-background/{n}.png") is TextureImporter importer)) continue;
            if (importer.filterMode == FilterMode.Point && importer.textureCompression == TextureImporterCompression.Uncompressed &&
                Mathf.Approximately(importer.spritePixelsPerUnit, 16f))
                continue;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = 16f;
            importer.SaveAndReimport();
        }
    }

    static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camera.tag = "MainCamera";
        var cam = camera.GetComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camera.transform.position = new Vector3(0f, 0f, -10f);

        var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var cinematic = new GameObject("Opening Cinematic", typeof(RectTransform));
        cinematic.AddComponent<OpeningCinematic>().art = LoadArt();

        foreach (var go in new[] { camera, events, cinematic })
            SceneManager.MoveGameObjectToScene(go, scene);

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorSceneManager.CloseScene(scene, true);
    }

    static void AddToBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ------------------------------------------------------------------ art

    static OpeningCinematicArt LoadArt()
    {
        const string foxy = "Assets/Sunny-land-files/Assets/Characters/Foxy/";
        const string ui = "Assets/Resources/ShopUI/";
        const string tiles = "Assets/FieldPlatform/Tilemap/tilemap.png";
        var art = new OpeningCinematicArt
        {
            nightSky = LoadSprite("Assets/night-background/1.png"),
            nightCloudsFar = LoadSprite("Assets/night-background/2.png"),
            nightCloudsNear = LoadSprite("Assets/night-background/3.png"),

            sunnyBack = LoadSprite("Assets/Sunny-land-files/Assets/environment/Background/back.png"),
            sunnyMiddle = LoadSprite("Assets/Sunny-land-files/Assets/environment/Background/middle.png"),
            forestBack = LoadSprite("Assets/ForestPlatform/Background.png"),
            fieldSunset = Enumerable.Range(1, 6).Select(i => LoadSprite($"Assets/FieldPlatform/sunset-bg/{i}.png")).ToArray(),

            groundTop = Named(tiles, "tilemap_18"),
            groundFill = Named(tiles, "tilemap_34"),
            wheatTall = Named(tiles, "tilemap_58"),
            wheatShort = Named(tiles, "tilemap_74"),

            foxIdle = Frames(foxy + "idle/sprites"),
            foxRun = Frames(foxy + "run/sprites"),
            foxLookUp = LoadSprite(foxy + "LookUp/sprites/f-01.png"),

            fragment = LoadSprite("Assets/misc/puzzle_20.png"),
            fragmentGlow = LoadSprite("Assets/misc/fx/puzzle_20_glow.png"),
            sparkle = Enumerable.Range(0, 4).Select(i => LoadSprite($"Assets/misc/fx/sparkle_{i}.png")).ToArray(),
            pickupBurst = Frames("Assets/Sunny-land-files/Assets/Misc/Sunnyland FX/Sprites/item-feedback"),

            drawing = AssetDatabase.LoadAssetAtPath<Texture2D>(ui + "level1_drawing.jpg"),
            rose = LoadSprite("Assets/misc/rose_20.png"),
            roseGlow = LoadSprite("Assets/misc/fx/rose_20_glow.png"),
            woodFrame = LoadSprite(ui + "window_wood.png"),
            creamPaper = LoadSprite(ui + "window_cream.png"),

            font = AssetDatabase.LoadAssetAtPath<Font>(ui + "Monogram Bitmap.fontsettings"),
            skipArrow = LoadSprite(ui + "btn_arrow_right_slate_normal.png"),
            skipArrowHover = LoadSprite(ui + "btn_arrow_right_slate_hover.png"),
            skipArrowPressed = LoadSprite(ui + "btn_arrow_right_slate_pressed.png"),
        };

        foreach (var field in typeof(OpeningCinematicArt).GetFields())
        {
            var value = field.GetValue(art);
            bool missing = value == null || value is Object o && o == null ||
                           value is System.Array a && (a.Length == 0 || a.Cast<object>().Any(x => x == null || x is Object e && e == null));
            if (missing) Debug.LogWarning($"[Opening Cinematic] Art not found: {field.Name}");
        }
        return art;
    }

    /// The (largest) sprite in a texture: also works for textures imported as Multiple.
    static Sprite LoadSprite(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .OrderByDescending(s => s.rect.width * s.rect.height).FirstOrDefault();

    static Sprite Named(string path, string name) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(s => s.name == name);

    /// Every frame in a folder, in file name order (f-01, f-02, ...).
    static Sprite[] Frames(string folder)
    {
        var sprites = new List<Sprite>();
        foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetDirectoryName(path)?.Replace('\\', '/') != folder) continue;
            var sprite = LoadSprite(path);
            if (sprite != null && !sprites.Contains(sprite)) sprites.Add(sprite);
        }
        return sprites.OrderBy(s => AssetDatabase.GetAssetPath(s)).ToArray();
    }
}
