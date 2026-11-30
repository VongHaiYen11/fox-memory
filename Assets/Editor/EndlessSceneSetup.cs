// Creates Assets/Scenes/Endless.unity: a test scene for the Endless Mode chunk streaming.
//   - Camera (with its Pixel Perfect / CameraFollow2D settings), the 2D global light, the HUD and Foxy are
//     COPIED from Level 3 (Level 3 is opened next to the new scene and closed again without saving).
//     Level 3's Foxy has jumpHeight 3.6, the value Endless Mode uses everywhere.
//   - CameraFollow2D: unboundedX on (no level bounds, no level walls; the left limit follows the oldest chunk).
//   - "Endless Run" object with ChunkSpawner: the three zones from Assets/Endless/Zones, starting in Sunny Land.
// No chaser and no zone backgrounds yet (later steps). Save the workshop chunks as prefabs first.
// Run from the menu:  Fox Memory > Endless > 4. Create Endless Test Scene   (asks before replacing the scene)

using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EndlessSceneSetup
{
    const string ScenePath = "Assets/Scenes/Endless.unity";
    const string SourceScene = "Assets/Scenes/Level3.unity";
    static readonly EndlessZone[] ZoneOrder = { EndlessZone.SunnyLand, EndlessZone.Forest, EndlessZone.Field };

    [MenuItem("Fox Memory/Endless/4. Create Endless Test Scene", priority = 4)]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[EndlessScene] Exit Play Mode first."); return; }
        var zones = ZoneOrder.Select(z => AssetDatabase.LoadAssetAtPath<ZoneDefinition>($"{EndlessChunkBuilder.ZoneDir}/{z}.asset")).ToList();
        if (zones.Any(z => !z || !z.entryChunk))
        {
            Debug.LogError("[EndlessScene] Zones are missing: run 'Fox Memory > Endless > 3. Save Workshop Chunks as Prefabs' first.");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) &&
            !EditorUtility.DisplayDialog("Endless test scene", $"{ScenePath} already exists. Replace it?", "Replace", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (!CopyPlayerRig(scene, out var cam, out var foxy)) return;
        var settings = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Level Settings.prefab");
        if (settings) PrefabUtility.InstantiatePrefab(settings, scene);

        var run = new GameObject("Endless Run");
        var spawner = run.AddComponent<ChunkSpawner>();
        spawner.zones = zones;
        spawner.startZone = zones[0];
        spawner.player = foxy.transform;
        spawner.viewCamera = cam;
        spawner.logChunks = true;
        bool backgrounds = EndlessBackgroundBuilder.AddTo(scene);   // if '5. Build Zone Backgrounds' has been run

        EditorSceneManager.SaveScene(scene, ScenePath);
        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
        Debug.Log($"[EndlessScene] Created {ScenePath}: Foxy, camera, light and HUD from Level 3, ChunkSpawner with " +
                  $"{zones.Count} zones{(backgrounds ? ", zone backgrounds" : " (no zone backgrounds yet: run '5. Build Zone Backgrounds')")}. " +
                  "Press Play; the Console lists every chunk placed.");
    }

    /// Copies Level 3's camera, 2D global light, HUD and Foxy into `scene` (Level 3 is only read), and sets the
    /// camera up for an open-ended level (no tilemap bounds, no level walls).
    public static bool CopyPlayerRig(Scene scene, out Camera cam, out GameObject foxy)
    {
        cam = null;
        foxy = null;
        var source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        GameObject cameraGo = null;
        foreach (var root in source.GetRootGameObjects())
        {
            bool isCamera = root.GetComponentInChildren<Camera>(true);
            bool isFoxy = root.GetComponentInChildren<FoxyController>(true);
            bool keep = isCamera || isFoxy || root.name.StartsWith("Global Light") || root.GetComponentInChildren<GameHUD>(true);
            if (!keep) continue;
            var copy = Object.Instantiate(root);
            copy.name = root.name;
            if (isCamera) cameraGo = copy;
            if (isFoxy) foxy = copy.GetComponentInChildren<FoxyController>(true).gameObject;
        }
        EditorSceneManager.CloseScene(source, true);

        if (!cameraGo || !foxy)
        {
            Debug.LogError("[EndlessScene] Level 3 has no camera or Foxy to copy.");
            return false;
        }
        cam = cameraGo.GetComponentInChildren<Camera>();
        var follow = cam.GetComponent<CameraFollow2D>();
        if (follow)
        {
            follow.target = foxy.transform;
            follow.unboundedX = true;
            follow.wallsAtLimits = false;
            follow.extendTopOverTiles = false;
            follow.limitToBackground = null;
            follow.minBottom = 0f;
            follow.maxTop = 20.25f;
        }
        else Debug.LogWarning("[EndlessScene] The copied camera has no CameraFollow2D.");
        return true;
    }
}
