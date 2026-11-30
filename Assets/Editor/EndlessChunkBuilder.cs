// Endless Mode chunks, in three steps (menu Fox Memory > Endless):
//   1. Extract Chunks to Workshop   copies the chunks out of Level 1/2/3 into Assets/Endless/ChunkWorkshop.unity,
//                                   side by side with gaps. Only chunks not in the workshop yet are added, so your
//                                   edits there are never overwritten (delete a chunk there to extract it again).
//   2. Playtest Selected Chunk      select a chunk in the workshop: Play starts with Foxy at its beginning.
//   3. Save Workshop Chunks as Prefabs   measures every workshop chunk (length, entry / exit heights, counts),
//                                   checks the rules, and writes the prefabs, ChunkDefinitions and ZoneDefinitions.
// Review and edit chunks in the workshop, not in the prefabs: step 3 replaces the prefabs with the workshop.
// Zone, difficulty and "zone entry" are set on each chunk's EndlessChunk in the workshop; weight and minimum
// difficulty level on its ChunkDefinition.
//
// READ-ONLY on the campaign: Level1/2/3.unity are opened next to the workshop, their tiles and objects are
// COPIED out, and the level scenes are closed again without saving. Nothing in them is moved or changed.
//
// What a chunk is made of:
//   - Grid + tilemaps: a copy of each of the level's tilemap objects (same renderer / collider / sorting
//     settings), holding only the tiles of the chosen columns, moved so the chunk's first column is at x = 0.
//     Level 2's ladder tilemap is left out and its "ladder openings" tiles are put back into Platforms, so the
//     platforms are whole again (no ladders in Endless Mode).
//   - Scenery: props, grass, trees, houses whose position is inside the columns (copied, not moved).
//   - Hazards: spikes (part of the chunk, reused as they are).
//   - Templates: enemies and collectibles (active in the workshop, inactive in the prefab). EndlessChunk spawns
//     fresh copies every time the chunk is placed. ItemCarrier is removed, so no enemy carries a memory item.
//   - Never copied: signs, puzzle pieces / memory items, the tree-house and its ladder, ladders, the player,
//     camera, light, HUD and the level background (zones get their own background later).
//
// The 10 extracted chunks are whole column ranges of the levels. The 3 designed chunks are put together from
// pieces of the same levels (ground columns, pit edges, islands, decoration) so they use exactly the same tiles.
// A few enemies / spikes are moved a few tiles where the campaign placed them right on a landing spot
// (agreed for Endless Mode); every move is logged.
//
// Output of step 3:
//   Assets/Endless/Chunks/Prefabs/<id>.prefab   chunk prefabs (EndlessChunk on the root)
//   Assets/Endless/Chunks/<id>.asset            ChunkDefinitions
//   Assets/Endless/Zones/<Zone>.asset           ZoneDefinitions (SunnyLand, Forest, Field)

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public static class EndlessChunkBuilder
{
    public const string RootDir = "Assets/Endless";
    public const string ChunkDir = RootDir + "/Chunks";
    public const string PrefabDir = ChunkDir + "/Prefabs";
    public const string ZoneDir = RootDir + "/Zones";
    const string PrefabSrc = "Assets/Prefab/";
    static readonly string[] LevelScenes = { null, "Assets/Scenes/Level1.unity", "Assets/Scenes/Level2.unity", "Assets/Scenes/Level3.unity" };

    // Objects (and everything under them) that never go into a chunk; matched in lower case against the name.
    static readonly string[] ExcludedNames = { "sign", "puzzle", "memory items", "tree-house", "blank-collider-house", "ladder" };
    // Tilemaps left out entirely, and tilemaps whose tiles go into another one.
    static readonly string[] DroppedLayers = { "Ladder" };
    static readonly Dictionary<string, string> MergedLayers = new Dictionary<string, string> { { "Platforms (ladder openings)", "Platforms" } };

    // ================================================================ chunk list
    static List<ChunkSpec> Specs() => new List<ChunkSpec>
    {
        // ---------------------------------------------------------------- Sunny Land (Level 1, cell 1)
        // Level 1's own beginning: its left edge, flat ground, the plant-house, no enemies. The run always starts here.
        // Runs to column 25 so it ends on flat ground below the 45-degree slope at column 22 (no slope at an edge).
        Extracted("sunny_meadow_start", "Meadow Start", EndlessZone.SunnyLand, ChunkDifficulty.Safe, 1, 2, 25, 3f, 1f, zoneEntry: true),
        // Level 1's ending. Starts at column 244, on the flat ground before the slope up to the bridge (256-257).
        Extracted("sunny_bridge_hollow", "Bridge Hollow", EndlessZone.SunnyLand, ChunkDifficulty.Safe, 1, 244, 291, 3f, 4f),
        Extracted("sunny_meadow_pits", "Meadow Pits", EndlessZone.SunnyLand, ChunkDifficulty.Easy, 1, 23, 88, 1f, 3f),
        Extracted("sunny_hilltop_spikes", "Hilltop Spikes", EndlessZone.SunnyLand, ChunkDifficulty.Medium, 1, 89, 146, 1f, 3f, b =>
        {
            // The frog sat 1 tile after the landing of the 6-wide pit: move it past the spike block.
            Move(b, "Frog", new Vector2(103.3f, 3.0f), to: new Vector2(113.3f, 3.0f));
        }),
        // Ends at column 204: columns 205-206 are a down-slope.
        Extracted("sunny_canopy_tunnel", "Canopy Tunnel", EndlessZone.SunnyLand, ChunkDifficulty.Hard, 1, 147, 204, 3f, 7f, b =>
        {
            // This frog lived on the tree-house balcony (removed): put it on the ground under the overhang instead.
            Move(b, "Frog", new Vector2(150.7f, 5.8f), to: new Vector2(164f, 3.0f));
        }),
        Designed("sunny_cliff_descent", "Cliff Descent", EndlessZone.SunnyLand, ChunkDifficulty.Hard, 1, 30, 7f, 4f, BuildCliffDescent, exitGap: 2f),

        // ---------------------------------------------------------------- Forest (Level 2, cell 1)
        Designed("forest_clearing", "Forest Clearing", EndlessZone.Forest, ChunkDifficulty.Safe, 2, 26, 2f, 2f, BuildForestClearing),
        Extracted("forest_floor", "Forest Floor", EndlessZone.Forest, ChunkDifficulty.Easy, 2, 0, 22, 2f, 2f),
        Extracted("forest_sunken_hollow", "Sunken Hollow", EndlessZone.Forest, ChunkDifficulty.Medium, 2, 23, 92, 2f, 2f, b =>
        {
            // The frog was 5 tiles after the landing of the first pit: move it further along the low ground.
            Move(b, "Frog", new Vector2(35.8f, 0.5f), to: new Vector2(43.8f, 0.5f));
        }),
        Designed("forest_low_branches", "Low Branches", EndlessZone.Forest, ChunkDifficulty.Medium, 2, 38, 2f, 2f, BuildLowBranches),
        Extracted("forest_bramble_gaps", "Bramble Gaps", EndlessZone.Forest, ChunkDifficulty.Hard, 2, 120, 190, 2f, 1f, b =>
        {
            Move(b, "spike", new Vector2(125.0f, 1.7f), to: new Vector2(122.0f, 1.7f));      // was on the take-off edge
            Move(b, "Frog", new Vector2(134.3f, 5.7f), to: new Vector2(137.5f, 5.7f));       // was on the landing spot
            Move(b, "Opossum", new Vector2(143.7f, 1.2f), to: new Vector2(146.0f, 1.2f), patrolRange: 1.5f);   // clear of the drop
        }),
        Designed("forest_root_steps", "Root Steps", EndlessZone.Forest, ChunkDifficulty.Medium, 2, 43, 1f, 2f, BuildRootSteps),

        // ---------------------------------------------------------------- Field (Level 3, cell 1.125)
        Designed("field_sunset_rest", "Sunset Rest", EndlessZone.Field, ChunkDifficulty.Safe, 3, 32, 3.375f, 3.375f, BuildSunsetRest),
        Extracted("field_sunset_slopes", "Sunset Slopes", EndlessZone.Field, ChunkDifficulty.Easy, 3, 154, 188, 3.375f, 1.125f),
        Extracted("field_rolling_field", "Rolling Field", EndlessZone.Field, ChunkDifficulty.Medium, 3, 65, 106, 3.375f, 3.375f),
        Extracted("field_floating_garden", "Floating Garden", EndlessZone.Field, ChunkDifficulty.Hard, 3, 107, 150, 3.375f, 3.375f, b =>
        {
            Move(b, "spike", new Vector2(126.7f, 3.3f), to: new Vector2(122.2f, 3.3f));      // was on the take-off edge
            Move(b, "Opossum", new Vector2(159.8f, 3.2f), to: new Vector2(164.3f, 3.2f));    // was right after the landing
        }),
        Designed("field_sunset_climb", "Sunset Climb", EndlessZone.Field, ChunkDifficulty.Hard, 3, 34, 1.125f, 3.375f, BuildSunsetClimb),
    };

    // ================================================================ designed chunks
    // Level 2 ground: rows 0-1, a 6-column cycle of middle tiles from column 65; column 64 is a left edge
    // (ground starts after a pit) and column 92 a right edge (ground ends before a pit). Bushes are in
    // Front Decoration rows 2-3. The 8-wide island is Platforms columns 36-43, rows 4-5.
    static readonly string[] ForestGroundLayers = { "Ground", "Front Decoration" };

    /// Safe: flat clearing, an island with a gem for a double jump, a cherry arc.
    static void BuildForestClearing(ChunkBuild b)
    {
        Stamp(b, 65, 90, 0, ForestGroundLayers, rowMax: 3);
        CopyObjects(b, 65f, 91f, 0f, decorOnly: true);                    // the trees of those columns
        Stamp(b, 34, 45, 13, new[] { "Platforms" }, rowMin: 4, rowMax: 5); // island at columns 15-22, top y 6
        foreach (var (x, y) in new[] { (4f, 3.0f), (5f, 3.7f), (6f, 4.0f), (7f, 3.7f), (8f, 3.0f), (11f, 2.7f), (12f, 2.7f) })
            AddPrefab(b, "Cherry", new Vector2(x, y));
        AddPrefab(b, "Gem", new Vector2(18.5f, 6.9f));
    }

    /// Medium: two low ceilings (islands with their underside at y 6, ground at y 2) over 3-wide pits.
    /// A short hop clears a pit under a ceiling; a full jump hits it. An opossum patrols under the second one.
    static void BuildLowBranches(ChunkBuild b)
    {
        Stamp(b, 65, 72, 0, ForestGroundLayers, rowMax: 3);    // columns 0-7
        Stamp(b, 92, 92, 8, ForestGroundLayers, rowMax: 3);    // right edge; pit at 9-11
        Stamp(b, 64, 64, 12, ForestGroundLayers, rowMax: 3);   // left edge
        Stamp(b, 65, 76, 13, ForestGroundLayers, rowMax: 3);   // columns 13-24
        Stamp(b, 92, 92, 25, ForestGroundLayers, rowMax: 3);   // right edge; pit at 26-28
        Stamp(b, 64, 64, 29, ForestGroundLayers, rowMax: 3);   // left edge
        Stamp(b, 65, 72, 30, ForestGroundLayers, rowMax: 3);   // columns 30-37
        CopyObjects(b, 65f, 73f, 0f, decorOnly: true);
        CopyObjects(b, 65f, 77f, 13f, decorOnly: true);
        CopyObjects(b, 65f, 73f, 30f, decorOnly: true);
        Stamp(b, 34, 45, 4, new[] { "Platforms" }, rowMin: 4, rowMax: 5, dy: 2);    // ceiling A: columns 6-13, rows 6-7
        Stamp(b, 34, 45, 21, new[] { "Platforms" }, rowMin: 4, rowMax: 5, dy: 2);   // ceiling B: columns 23-30
        foreach (var (x, y) in new[] { (3f, 2.7f), (4f, 2.7f), (5f, 2.7f), (10.5f, 4.0f), (17f, 2.7f), (18f, 2.7f), (27.5f, 4.0f), (33f, 2.7f), (34f, 2.7f) })
            AddPrefab(b, "Cherry", new Vector2(x, y));
        AddPrefab(b, "Gem", new Vector2(27f, 8.7f));   // on top of ceiling B (double jump from the open ground)
        AddPrefab(b, "Opossum", new Vector2(23.5f, 2.5f), go => { var e = go.GetComponent<EnemyBase>(); if (e) e.patrolRange = 1.5f; });
    }

    // Level 3 ground: rows 0-2 (top row of tile 1, fill tile 0), columns 307-336 are plain ground.
    // Columns 245-252 hold a 1-tile bump (246-251, row 3) and a tree in the Decoration tilemap (252-255).
    static readonly string[] FieldGroundLayers = { "Ground", "Decoration" };

    /// Safe: flat sunset ground with one gentle bump and a tree, cherries over the bump.
    static void BuildSunsetRest(ChunkBuild b)
    {
        Stamp(b, 307, 314, 0, FieldGroundLayers, rowMax: 5);
        Stamp(b, 244, 255, 8, FieldGroundLayers, rowMax: 5);   // bump at columns 10-15, tree at 16-19
        Stamp(b, 315, 326, 20, FieldGroundLayers, rowMax: 5);
        const float c = 1.125f;
        foreach (var (col, y) in new[] { (4f, 4.1f), (5f, 4.1f), (6f, 4.1f), (11f, 5.3f), (12f, 5.6f), (13f, 5.6f), (14f, 5.3f), (24f, 4.1f), (25f, 4.1f), (26f, 4.1f) })
            AddPrefab(b, "Cherry", new Vector2(col * c, y));
        AddPrefab(b, "Gem", new Vector2(20.5f * c, 6.6f));
    }

    // ---------------------------------------------------------------- connectors (the 3 newer chunks)
    // Each starts where a chunk with no same-height follower ends, so those chunks don't end the zone visit.

    /// Sunny Land, Hard, after Canopy Tunnel (ends at y 7). Level 1's tall pillar (columns 225-231: flat top,
    /// right corner, rows 0-7) one row lower gives flat y 7 ground with a real cliff edge. Then three 5-wide
    /// platforms (Level 1 columns 46-50, row 4) step down over a pit, a spike on the middle one and an eagle
    /// between the last two. It ends on the last platform (top y 4) plus a 2 u gap, so any Sunny chunk starting
    /// at y 1, 3 or 4 can follow it.
    static void BuildCliffDescent(ChunkBuild b)
    {
        Stamp(b, 225, 231, 0, new[] { "Ground" }, rowMin: 0, rowMax: 7, dy: -1);   // columns 0-6, top y 7
        Stamp(b, 46, 50, 9, new[] { "Platform" }, rowMin: 4, rowMax: 4, dy: 1);    // 9-13, top y 6 (gap 2, drop 1)
        Stamp(b, 46, 50, 17, new[] { "Platform" }, rowMin: 4, rowMax: 4);          // 17-21, top y 5 (gap 3, drop 1)
        Stamp(b, 46, 50, 25, new[] { "Platform" }, rowMin: 4, rowMax: 4, dy: -1);  // 25-29, top y 4 (gap 3, drop 1)
        AddPrefab(b, "spike", new Vector2(20.5f, 5f));                             // land on 17-19, hop over it
        AddPrefab(b, "Eagle", new Vector2(23.5f, 8.5f));
        foreach (var (x, y) in new[] { (8f, 8.2f), (15.5f, 7.2f), (23.5f, 6.2f) }) AddPrefab(b, "Cherry", new Vector2(x, y));
        AddPrefab(b, "Gem", new Vector2(27.5f, 5.7f));
    }

    /// Forest, Medium, after Bramble Gaps (ends on the low ground, y 1). Level 2 low ground (columns 187-192 cycle,
    /// right edge 193), a 3-wide pit up onto normal ground (left edge 64, middle 65+, right edge 92), a 4-wide pit,
    /// normal ground to the end (y 2). An island with an opossum over the middle stretch, a frog well after the
    /// second landing.
    static void BuildRootSteps(ChunkBuild b)
    {
        Stamp(b, 187, 192, 0, ForestGroundLayers, rowMax: 2);    // low ground 0-5
        Stamp(b, 187, 192, 6, ForestGroundLayers, rowMax: 2);    // 6-11
        Stamp(b, 193, 193, 12, ForestGroundLayers, rowMax: 2);   // right edge; pit 13-15
        Stamp(b, 64, 64, 16, ForestGroundLayers, rowMax: 3);     // left edge of normal ground (y 2)
        Stamp(b, 65, 76, 17, ForestGroundLayers, rowMax: 3);     // 17-28
        Stamp(b, 92, 92, 29, ForestGroundLayers, rowMax: 3);     // right edge; pit 30-33
        Stamp(b, 64, 64, 34, ForestGroundLayers, rowMax: 3);
        Stamp(b, 65, 72, 35, ForestGroundLayers, rowMax: 3);     // 35-42
        CopyObjects(b, 187f, 194f, 0f, decorOnly: true);
        CopyObjects(b, 65f, 77f, 17f, decorOnly: true);
        CopyObjects(b, 65f, 73f, 35f, decorOnly: true);
        Stamp(b, 34, 45, 18, new[] { "Platforms" }, rowMin: 4, rowMax: 5);         // island 20-27, top y 6
        AddPrefab(b, "Opossum", new Vector2(23.5f, 6.5f), go => { var e = go.GetComponent<EnemyBase>(); if (e) e.patrolRange = 2f; });
        AddPrefab(b, "Frog", new Vector2(40f, 2.0f));                              // 6 tiles after the landing at 34
        foreach (var (x, y) in new[] { (8f, 1.7f), (9f, 1.7f), (14.5f, 3.4f), (31.5f, 4.0f), (37f, 2.7f) }) AddPrefab(b, "Cherry", new Vector2(x, y));
        AddPrefab(b, "Gem", new Vector2(21f, 7.3f));
    }

    /// Field, Hard, after Sunset Slopes (ends on the low ground, y 1.125). Level 3 low ground (columns 181-188), then
    /// three 3-wide platforms (Level 3 columns 142-144, row 5) climbing over a pit, two eagles, and up onto the
    /// high ground (columns 306-316, y 3.375) with a frog well after the landing.
    static void BuildSunsetClimb(ChunkBuild b)
    {
        const float c = 1.125f;
        Stamp(b, 181, 188, 0, FieldGroundLayers, rowMax: 3);                        // low ground 0-7, y 1.125
        Stamp(b, 142, 144, 9, new[] { "Platforms" }, rowMin: 5, rowMax: 5, dy: -3); // 9-11, top y 3.375 (gap 1, up 2.25)
        Stamp(b, 142, 144, 14, new[] { "Platforms" }, rowMin: 5, rowMax: 5, dy: -1);// 14-16, top y 5.625 (gap 2, up 2.25)
        Stamp(b, 142, 144, 19, new[] { "Platforms" }, rowMin: 5, rowMax: 5, dy: -2);// 19-21, top y 4.5 (gap 2, down 1.125)
        Stamp(b, 306, 316, 23, FieldGroundLayers, rowMax: 5);                       // high ground 23-33, y 3.375
        AddPrefab(b, "Eagle", new Vector2(12.5f * c, 7.5f));
        AddPrefab(b, "Eagle", new Vector2(20f * c, 8.5f));
        AddPrefab(b, "Frog", new Vector2(30f * c, 3.4f));                           // 7 tiles after the landing at 23
        foreach (var (col, y) in new[] { (8f, 3.3f), (12.5f, 5.6f), (17.5f, 6.9f), (22f, 5.0f) }) AddPrefab(b, "Cherry", new Vector2(col * c, y));
        AddPrefab(b, "Gem", new Vector2(15f * c, 6.6f));
    }

    // ================================================================ 1. extract into the workshop
    [MenuItem("Fox Memory/Endless/1. Extract Chunks to Workshop", priority = 1)]
    public static void ExtractToWorkshop()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[EndlessChunks] Exit Play Mode first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EnsureFolder(RootDir);
        var ws = OpenWorkshop(createIfMissing: true);
        if (!ws.IsValid()) return;
        var chunksRoot = ChunksRoot(ws);
        var present = new HashSet<string>(WorkshopChunks(ws).Select(c => c.name));
        float cursor = WorkshopChunks(ws).Select(c => c.transform.position.x + c.length).DefaultIfEmpty(-WorkshopSpacing).Max() + WorkshopSpacing;

        var levels = new LevelSource[LevelScenes.Length];
        int added = 0, kept = 0;
        try
        {
            for (int i = 1; i < LevelScenes.Length; i++)
            {
                levels[i] = LevelSource.Open(LevelScenes[i]);
                if (levels[i] == null) { Debug.LogError($"[EndlessChunks] Could not open {LevelScenes[i]}"); return; }
            }
            SceneManager.SetActiveScene(ws);   // copies go into the workshop, never into a level

            FixEdgeSlopes(ws, levels);         // chunks already in the workshop (possibly edited): only their edges

            foreach (var spec in Specs())
            {
                if (present.Contains(spec.id)) { kept++; continue; }
                var b = new ChunkBuild(spec, levels[spec.level]);
                spec.build(b);
                var chunk = FinishInWorkshop(b);
                chunk.transform.SetParent(chunksRoot, false);
                chunk.transform.position = new Vector3(Mathf.Ceil(cursor), 0f, 0f);
                cursor = Mathf.Ceil(cursor) + chunk.length + WorkshopSpacing;
                added++;
            }
        }
        finally
        {
            foreach (var l in levels) if (l != null && l.scene.IsValid()) EditorSceneManager.CloseScene(l.scene, true);
        }
        Debug.Log($"[EndlessChunks] Workshop {WorkshopPath}: {added} chunks extracted, {kept} already there and left " +
                  "untouched (delete a chunk from the workshop and extract again to copy it from its level afresh). " +
                  "Edit them in the Scene view; every Ctrl/Cmd+S applies your changes to the prefabs.");
        EndlessWorkshopAutoApply.MarkAllChanged();
        verboseNextApply = true;
        EditorSceneManager.MarkSceneDirty(ws);
        EditorSceneManager.SaveScene(ws);   // applies: writes every chunk's prefab, definition and zone
    }

    // ================================================================ 2. playtest one chunk
    [MenuItem("Fox Memory/Endless/2. Playtest Selected Chunk", priority = 2)]
    static void PlaytestSelected()
    {
        var chunk = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInParent<EndlessChunk>() : null;
        var playtest = Object.FindAnyObjectByType<ChunkWorkshopPlaytest>();
        if (!chunk || !playtest || chunk.gameObject.scene.path != WorkshopPath)
        {
            Debug.LogError("[EndlessChunks] Open the workshop scene and select a chunk (or anything inside one) first.");
            return;
        }
        playtest.startAt = chunk;
        EditorUtility.SetDirty(playtest);
        EditorSceneManager.SaveScene(chunk.gameObject.scene);   // falling into a pit reloads the saved scene
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Fox Memory/Endless/2. Playtest Selected Chunk", true)]
    static bool PlaytestSelectedValid() => !EditorApplication.isPlaying && Selection.activeGameObject;

    // ================================================================ 3. apply (also automatic on every save)
    // Saving the workshop scene (Ctrl/Cmd+S) applies it: EndlessWorkshopAutoApply calls MeasureBeforeSave just
    // before the scene is written (so measured heights are saved with it) and ApplyAfterSave right after.
    // Only chunks changed since the last save are re-saved as prefabs; this menu re-saves all of them.
    [MenuItem("Fox Memory/Endless/3. Apply All Workshop Chunks Now", priority = 3)]
    static void ApplyAllFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[EndlessChunks] Exit Play Mode first."); return; }
        var ws = SceneManager.GetActiveScene();
        if (ws.path != WorkshopPath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ws = OpenWorkshop(createIfMissing: false);
            if (!ws.IsValid()) { Debug.LogError("[EndlessChunks] No workshop yet: run '1. Extract Chunks to Workshop' first."); return; }
        }
        EndlessWorkshopAutoApply.MarkAllChanged();
        verboseNextApply = true;
        EditorSceneManager.MarkSceneDirty(ws);
        EditorSceneManager.SaveScene(ws);
    }

    static readonly List<string> measuredOk = new List<string>();
    static readonly List<string> pendingProblems = new List<string>();
    static bool verboseNextApply;

    /// Before the workshop is written: measure the changed chunks (and any without a prefab yet).
    /// changed = null means every chunk.
    public static void MeasureBeforeSave(Scene ws, ICollection<string> changed)
    {
        measuredOk.Clear();
        pendingProblems.Clear();
        workshopSavedBefore = WorkshopFileTime();   // still the previous save: the scene isn't written yet
        foreach (var chunk in WorkshopChunks(ws))
        {
            bool needed = changed == null || changed.Contains(chunk.name) || !LoadDef(chunk.name) || !LoadDef(chunk.name).prefab;
            if (needed && Measure(chunk, pendingProblems)) measuredOk.Add(chunk.name);
        }
        int moved = ArrangeWorkshop(ws, onlyIfCrowded: true, undo: false);   // a chunk got wider: keep them apart
        if (moved > 0) Debug.Log($"[EndlessChunks] Workshop: {moved} chunk(s) moved sideways so no two overlap.");
    }

    // ================================================================ workshop layout
    [MenuItem("Fox Memory/Endless/Arrange Workshop", priority = 21)]
    static void ArrangeFromMenu()
    {
        var ws = SceneManager.GetActiveScene();
        if (ws.path != WorkshopPath) { Debug.LogError("[EndlessChunks] Open the chunk workshop first."); return; }
        int moved = ArrangeWorkshop(ws, onlyIfCrowded: false, undo: true);
        if (moved > 0) EditorSceneManager.MarkSceneDirty(ws);
        Debug.Log($"[EndlessChunks] Workshop arranged: {moved} chunk(s) moved. Save to keep it.");
    }

    /// Lays the workshop chunks out left to right in their current order, each WorkshopSpacing after the previous
    /// one's right edge (widths taken from their tiles as they are now). Only sideways: y stays 0, so playtesting
    /// and falling into pits work as in the game. onlyIfCrowded = do nothing unless two chunks are too close.
    static int ArrangeWorkshop(Scene ws, bool onlyIfCrowded, bool undo)
    {
        var chunks = WorkshopChunks(ws).OrderBy(c => c.transform.position.x).ToList();
        if (chunks.Count == 0) return 0;
        var widths = chunks.Select(Width).ToList();
        if (onlyIfCrowded)
        {
            bool crowded = false;
            for (int i = 1; i < chunks.Count && !crowded; i++)
                crowded = chunks[i].transform.position.x < chunks[i - 1].transform.position.x + widths[i - 1] + 4f;
            if (!crowded) return 0;
        }
        int moved = 0;
        float cursor = chunks[0].transform.position.x;
        for (int i = 0; i < chunks.Count; i++)
        {
            var t = chunks[i].transform;
            float x = i == 0 ? cursor : Mathf.Ceil(cursor);
            if (Mathf.Abs(t.position.x - x) > 0.001f || Mathf.Abs(t.position.y) > 0.001f)
            {
                if (undo) Undo.RecordObject(t, "Arrange workshop");
                t.position = new Vector3(x, 0f, t.position.z);
                moved++;
            }
            cursor = x + widths[i] + WorkshopSpacing;
        }
        return moved;
    }

    /// How wide a workshop chunk is right now: its tiles (any tilemap) plus its exit gap, at least its Length.
    static float Width(EndlessChunk chunk)
    {
        var grid = chunk.GetComponentInChildren<Grid>(true);
        float cell = grid ? grid.cellSize.x : 1f;
        int maxCol = -1;
        foreach (var tm in chunk.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>(true))
            foreach (var p in tm.cellBounds.allPositionsWithin)
                if (p.x > maxCol && tm.HasTile(p)) maxCol = p.x;
        return Mathf.Max(chunk.length, (maxCol + 1) * cell + chunk.exitGap);
    }

    /// After the workshop is written: save the measured chunks as prefabs, rebuild the zones, report.
    public static void ApplyAfterSave(Scene ws)
    {
        EnsureFolder(ChunkDir); EnsureFolder(PrefabDir); EnsureFolder(ZoneDir);
        var problems = new List<string>(pendingProblems);
        var all = new List<(EndlessChunk chunk, ChunkDefinition def)>();
        int applied = 0;
        try
        {
            var chunks = WorkshopChunks(ws);
            for (int i = 0; i < chunks.Count; i++)
            {
                var chunk = chunks[i];
                ChunkDefinition def;
                if (measuredOk.Contains(chunk.name))
                {
                    EditorUtility.DisplayProgressBar("Endless chunks", $"Saving {chunk.name}", (float)i / chunks.Count);
                    def = SavePrefab(chunk, verboseNextApply);
                    applied++;
                }
                else def = LoadDef(chunk.name);
                if (def && def.prefab) all.Add((chunk, def));
            }
            BuildZones(all, problems);
            AssetDatabase.SaveAssets();
        }
        finally { EditorUtility.ClearProgressBar(); }

        if (verboseNextApply) ReportTransitions(all.Select(t => t.def).ToList(), problems);
        foreach (var p in problems) Debug.LogWarning("[EndlessChunks] " + p);
        if (applied > 0 || problems.Count > 0)
            Debug.Log($"[EndlessChunks] Workshop saved: {applied} changed chunk{(applied == 1 ? "" : "s")} applied to prefabs " +
                      $"({string.Join(", ", measuredOk)})" + (problems.Count > 0 ? $"; {problems.Count} warnings above." : "."));
        verboseNextApply = false;
        measuredOk.Clear();
        pendingProblems.Clear();
    }

    static ChunkDefinition LoadDef(string id) => AssetDatabase.LoadAssetAtPath<ChunkDefinition>($"{ChunkDir}/{id}.asset");

    // ================================================================ prefabs edited directly (not in the workshop)
    static System.DateTime workshopSavedBefore = System.DateTime.MinValue;

    static System.DateTime WorkshopFileTime() =>
        System.IO.File.Exists(WorkshopPath) ? System.IO.File.GetLastWriteTime(WorkshopPath) : System.DateTime.MinValue;

    static string FileHash(string path)
    {
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return "";
        using (var md5 = System.Security.Cryptography.MD5.Create())
            return BitConverter.ToString(md5.ComputeHash(System.IO.File.ReadAllBytes(path)));
    }

    /// True if the chunk's prefab file was changed after the workshop last wrote it (someone edited the prefab itself).
    /// Uses the fingerprint stored at the last workshop save; for prefabs saved before fingerprints existed, a prefab
    /// written more than a minute after the workshop's last save counts as edited.
    public static bool EditedOutsideWorkshop(ChunkDefinition def, System.DateTime workshopSaved)
    {
        if (!def || !def.prefab) return false;
        string path = AssetDatabase.GetAssetPath(def.prefab);
        if (!System.IO.File.Exists(path)) return false;
        if (!string.IsNullOrEmpty(def.savedPrefabHash)) return FileHash(path) != def.savedPrefabHash;
        return workshopSaved != System.DateTime.MinValue &&
               System.IO.File.GetLastWriteTime(path) > workshopSaved.AddSeconds(60);
    }

    [MenuItem("Fox Memory/Endless/Pull Prefab Edits into Workshop", priority = 20)]
    static void PullPrefabEdits()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[EndlessChunks] Exit Play Mode first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var savedAt = WorkshopFileTime();
        var ws = OpenWorkshop(createIfMissing: false);
        if (!ws.IsValid()) { Debug.LogError("[EndlessChunks] No workshop yet."); return; }
        var edited = WorkshopChunks(ws).Select(c => (chunk: c, def: LoadDef(c.name)))
                                       .Where(t => EditedOutsideWorkshop(t.def, savedAt)).ToList();
        if (edited.Count == 0)
        {
            Debug.Log("[EndlessChunks] No prefab was edited outside the workshop: nothing to pull.");
            return;
        }
        string list = string.Join("\n", edited.Select(t => "- " + t.chunk.name));
        if (!EditorUtility.DisplayDialog("Pull prefab edits into the workshop?",
                "These chunk prefabs were edited directly, so the workshop has an older version:\n\n" + list +
                "\n\nThe workshop's copy of each is replaced by the prefab as it is now (your prefab edits). A backup of the " +
                "workshop is saved first (Assets/Endless/Backups) and Ctrl/Cmd+Z undoes it.",
                "Pull into the workshop", "Cancel"))
            return;
        string backup = BackupWorkshop();
        foreach (var (old, def) in edited)
        {
            var parent = old.transform.parent;
            int sibling = old.transform.GetSiblingIndex();
            Vector3 pos = old.transform.position;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(def.prefab.gameObject, ws);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            go.name = def.id;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.SetSiblingIndex(sibling);
            var chunk = go.GetComponent<EndlessChunk>();
            if (chunk.templates) chunk.templates.gameObject.SetActive(true);   // visible / editable in the workshop
            Undo.RegisterCreatedObjectUndo(go, "Pull prefab edits");
            Undo.DestroyObjectImmediate(old.gameObject);
            def.savedPrefabHash = FileHash(AssetDatabase.GetAssetPath(def.prefab));   // workshop and prefab agree again
            EditorUtility.SetDirty(def);
            EndlessWorkshopAutoApply.MarkChanged(def.id);
        }
        ArrangeWorkshop(ws, onlyIfCrowded: true, undo: true);   // a pulled chunk may be wider than before
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(ws);
        EditorSceneManager.SaveScene(ws);
        Debug.Log($"[EndlessChunks] Pulled {edited.Count} prefab edit(s) into the workshop ({string.Join(", ", edited.Select(t => t.chunk.name))}). " +
                  $"Backup of the workshop before: {backup}");
    }

    // ================================================================ workshop scene
    public const string WorkshopPath = RootDir + "/ChunkWorkshop.unity";
    const float WorkshopSpacing = 16f;   // empty space between chunks in the workshop

    static Scene OpenWorkshop(bool createIfMissing)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(WorkshopPath))
            return EditorSceneManager.OpenScene(WorkshopPath, OpenSceneMode.Single);
        if (!createIfMissing) return default;
        var ws = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (!EndlessSceneSetup.CopyPlayerRig(ws, out _, out var foxy)) return default;
        var pt = new GameObject("Playtest").AddComponent<ChunkWorkshopPlaytest>();
        pt.player = foxy.transform;
        new GameObject("Chunks");
        EditorSceneManager.SaveScene(ws, WorkshopPath);
        return ws;
    }

    static Transform ChunksRoot(Scene ws)
    {
        var root = ws.GetRootGameObjects().FirstOrDefault(g => g.name == "Chunks");
        if (!root) { root = new GameObject("Chunks"); SceneManager.MoveGameObjectToScene(root, ws); }
        return root.transform;
    }

    static List<EndlessChunk> WorkshopChunks(Scene ws) =>
        ws.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EndlessChunk>(true)).ToList();

    // ================================================================ building blocks
    class LevelSource
    {
        public Scene scene;
        public float cell = 1f;
        public Vector3 gridPosition;
        public Vector3? foxyPosition;   // where the level's Foxy starts (used as a chunk's spawn point if inside it)
        public readonly Dictionary<string, Tilemap> maps = new Dictionary<string, Tilemap>();
        public readonly List<Transform> units = new List<Transform>();

        public static LevelSource Open(string path)
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path)) return null;
            var l = new LevelSource { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) };
            foreach (var root in l.scene.GetRootGameObjects())
            {
                foreach (var tm in root.GetComponentsInChildren<Tilemap>(true))
                {
                    var grid = tm.GetComponentInParent<Grid>();
                    if (!grid) continue;
                    l.cell = grid.cellSize.x;
                    l.gridPosition = grid.transform.position;
                    l.maps[tm.name.Trim()] = tm;
                }
                var foxy = root.GetComponentInChildren<FoxyController>(true);
                if (foxy) l.foxyPosition = foxy.transform.position;
                if (IsSkippedRoot(root)) continue;
                Collect(root.transform, l.units);
            }
            return l;
        }

        static bool IsSkippedRoot(GameObject root) =>
            root.name.StartsWith("Global Light") || root.GetComponentInChildren<Camera>(true) ||
            root.GetComponentInChildren<FoxyController>(true) || root.GetComponentInChildren<GameHUD>(true) ||
            root.name == "EventSystem";

        /// Copyable objects: anything with a renderer, collider or gameplay script, not inside an excluded group.
        static void Collect(Transform t, List<Transform> into)
        {
            string n = t.name.Trim().ToLowerInvariant();
            if (ExcludedNames.Any(n.Contains)) return;
            if (t.name == "Background" || t.GetComponent<Grid>() || t.GetComponent<Tilemap>() || t.GetComponent<Ladder>()) return;
            var item = t.GetComponent<Collectible>();
            if (item && item.type == CollectibleType.Memory) return;
            if (t.GetComponent<Renderer>() || t.GetComponent<Collider2D>() || t.GetComponent<EnemyBase>() || item || t.GetComponent<Hazard>())
            {
                into.Add(t);
                return;
            }
            foreach (Transform c in t) Collect(c, into);
        }
    }

    class ChunkBuild
    {
        public readonly ChunkSpec spec;
        public readonly LevelSource src;
        public readonly GameObject root;
        public readonly Transform grid, scenery, hazards, templates;
        public readonly Dictionary<string, Tilemap> maps = new Dictionary<string, Tilemap>();
        public readonly List<(GameObject clone, Vector3 sourcePos)> copies = new List<(GameObject, Vector3)>();
        /// Editing a chunk that is already in the workshop: new objects are registered with Undo.
        public readonly bool undo;

        /// Wraps a chunk already in the workshop (your edits stay; only what the caller changes is changed).
        public ChunkBuild(ChunkSpec spec, LevelSource src, EndlessChunk existing)
        {
            this.spec = spec;
            this.src = src;
            undo = true;
            root = existing.gameObject;
            grid = existing.GetComponentInChildren<Grid>(true).transform;
            scenery = Group("Scenery");
            hazards = Group("Hazards");
            templates = existing.templates ? existing.templates : Group("Templates");
            foreach (var tm in grid.GetComponentsInChildren<Tilemap>(true)) maps[tm.name.Trim()] = tm;
        }

        Transform Group(string name)
        {
            var t = root.transform.Find(name);
            if (t) return t;
            t = Child(name);
            Undo.RegisterCreatedObjectUndo(t.gameObject, "Fix chunk edges");
            return t;
        }

        public ChunkBuild(ChunkSpec spec, LevelSource src)
        {
            this.spec = spec;
            this.src = src;
            root = new GameObject(spec.id);
            var g = new GameObject("Grid", typeof(Grid));
            g.GetComponent<Grid>().cellSize = new Vector3(src.cell, src.cell, 0f);
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = new Vector3(0f, src.gridPosition.y, 0f);
            grid = g.transform;
            scenery = Child("Scenery");
            hazards = Child("Hazards");
            templates = Child("Templates");
        }

        Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root.transform, false);
            return t;
        }

        /// The chunk's copy of a level tilemap (made empty on first use, same components and settings).
        public Tilemap Layer(string name)
        {
            if (maps.TryGetValue(name, out var tm)) return tm;
            var source = src.maps[name];
            var go = Object.Instantiate(source.gameObject, grid, false);
            go.name = source.name;
            go.transform.localPosition = source.transform.localPosition;
            tm = go.GetComponent<Tilemap>();
            tm.ClearAllTiles();
            if (undo) Undo.RegisterCreatedObjectUndo(go, "Fix chunk edges");
            maps[name] = tm;
            return tm;
        }
    }

    /// Copies tile columns srcX0..srcX1 (inclusive) of the level to chunk column dstX onwards, rows shifted by dy.
    /// layers = null: every tilemap of the level (except DroppedLayers; MergedLayers go into their target).
    static void Stamp(ChunkBuild b, int srcX0, int srcX1, int dstX, string[] layers = null,
                      int rowMin = int.MinValue, int rowMax = int.MaxValue, int dy = 0)
    {
        foreach (var kv in b.src.maps)
        {
            string name = kv.Key;
            if (layers != null && !layers.Contains(name)) continue;
            if (DroppedLayers.Contains(name)) continue;
            string target = MergedLayers.TryGetValue(name, out var t) && b.src.maps.ContainsKey(t) ? t : name;
            var from = kv.Value;
            var cb = from.cellBounds;
            int y0 = Mathf.Max(cb.yMin, rowMin), y1 = Mathf.Min(cb.yMax - 1, rowMax);
            Tilemap to = null;
            for (int x = srcX0; x <= srcX1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    var p = new Vector3Int(x, y, 0);
                    var tile = from.GetTile(p);
                    if (!tile) continue;
                    if (!to) to = b.Layer(target);
                    var dst = new Vector3Int(x - srcX0 + dstX, y + dy, 0);
                    if (b.undo && to.HasTile(dst)) continue;   // a chunk you edited: never overwrite a tile you placed
                    to.SetTile(new TileChangeData(dst, tile, from.GetColor(p), from.GetTransformMatrix(p)), true);
                }
        }
    }

    /// Copies the level objects whose x is in [srcX0, srcX1) (world units), shifted so srcX0 lands on dstX.
    static void CopyObjects(ChunkBuild b, float srcX0, float srcX1, float dstX, bool decorOnly = false)
    {
        float cell = b.src.cell;
        srcX0 *= cell; srcX1 *= cell; dstX *= cell;   // arguments are in tile columns
        foreach (var u in b.src.units)
        {
            Vector3 p = u.position;
            if (p.x < srcX0 || p.x >= srcX1) continue;
            bool template = u.GetComponent<EnemyBase>() || u.GetComponent<Collectible>();
            bool hazard = u.GetComponent<Hazard>();
            if (decorOnly && (template || hazard)) continue;

            var clone = Object.Instantiate(u.gameObject);
            clone.name = u.name;
            clone.transform.SetPositionAndRotation(p + new Vector3(dstX - srcX0 + b.root.transform.position.x, 0f, 0f), u.rotation);
            clone.transform.localScale = u.lossyScale;
            clone.transform.SetParent(template ? b.templates : hazard ? b.hazards : b.scenery, true);
            foreach (var carrier in clone.GetComponentsInChildren<ItemCarrier>(true)) Object.DestroyImmediate(carrier);
            if (b.undo) Undo.RegisterCreatedObjectUndo(clone, "Fix chunk edges");
            b.copies.Add((clone, p));
        }
    }

    /// Moves a copied enemy / hazard: the one named name* closest to its level position `from`, to level position `to`.
    static void Move(ChunkBuild b, string name, Vector2 from, Vector2 to, float patrolRange = -1f)
    {
        var match = b.copies.Where(c => c.clone.name.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                            .OrderBy(c => Vector2.Distance(c.sourcePos, from)).FirstOrDefault();
        if (!match.clone || Vector2.Distance(match.sourcePos, from) > 1.5f)
        {
            Debug.LogWarning($"[EndlessChunks] {b.spec.id}: no '{name}' near {from} to move.");
            return;
        }
        match.clone.transform.position += (Vector3)(to - (Vector2)match.sourcePos);
        var enemy = match.clone.GetComponent<EnemyBase>();
        if (enemy && patrolRange > 0f) enemy.patrolRange = patrolRange;
        Debug.Log($"[EndlessChunks] {b.spec.id}: moved {match.clone.name} from level x {match.sourcePos.x:F1} to {to.x:F1}" +
                  (patrolRange > 0f ? $" (patrol range {patrolRange})" : ""));
    }

    /// Places a prefab from Assets/Prefab at a chunk-local position (enemies / collectibles become templates).
    static void AddPrefab(ChunkBuild b, string prefabName, Vector2 local, Action<GameObject> tweak = null)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabSrc + prefabName + ".prefab");
        if (!prefab) { Debug.LogWarning($"[EndlessChunks] Missing {PrefabSrc}{prefabName}.prefab"); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        bool template = go.GetComponent<EnemyBase>() || go.GetComponent<Collectible>();
        go.transform.SetParent(template ? b.templates : go.GetComponent<Hazard>() ? b.hazards : b.scenery, false);
        go.transform.localPosition = new Vector3(local.x, local.y, 0f);
        tweak?.Invoke(go);
    }

    // ================================================================ finishing
    /// Turns a freshly built chunk into a workshop chunk: colliders generated, EndlessChunk filled in,
    /// Templates left ACTIVE so its enemies and items can be seen, edited and playtested in the workshop.
    static EndlessChunk FinishInWorkshop(ChunkBuild b)
    {
        var spec = b.spec;
        float cell = b.src.cell, gridY = b.grid.localPosition.y;
        foreach (var tm in b.maps.Values) RefreshColliders(tm);

        var chunk = b.root.AddComponent<EndlessChunk>();
        chunk.exitGap = spec.exitGap;
        chunk.length = spec.widthCells * cell + spec.exitGap;
        chunk.entryHeight = GroundTop(b.maps.Values, cell, gridY, 0);
        int last = spec.widthCells - 1;
        chunk.exitIsOpen = spec.exitGap > 0f || float.IsNaN(GroundTop(b.maps.Values, cell, gridY, last));
        chunk.exitHeight = chunk.exitIsOpen ? HighestTop(b.maps.Values, cell, gridY, last) : GroundTop(b.maps.Values, cell, gridY, last);
        chunk.templates = b.templates;
        chunk.zone = spec.zone;
        chunk.difficulty = spec.difficulty;
        chunk.zoneEntry = spec.zoneEntry;
        chunk.source = spec.source;

        // Spawn point: the campaign Foxy's start if it lies in this chunk, otherwise 1.5 tiles in from the entry.
        float spawnX = 1.5f * cell;
        if (spec.sourceX0 >= 0 && b.src.foxyPosition is Vector3 fp)
        {
            float local = fp.x - spec.sourceX0 * cell;
            if (local > 0.5f && local < chunk.length - 0.5f) spawnX = local;
        }
        chunk.spawnPoint = new Vector2(spawnX, chunk.entryHeight);   // height measured on save

        if (float.IsNaN(chunk.entryHeight) || Mathf.Abs(chunk.entryHeight - spec.entry) > 0.01f)
            Debug.LogWarning($"[EndlessChunks] {spec.id}: entry ground is at {chunk.entryHeight} (expected {spec.entry}).");
        if (float.IsNaN(chunk.exitHeight) || Mathf.Abs(chunk.exitHeight - spec.exit) > 0.01f)
            Debug.LogWarning($"[EndlessChunks] {spec.id}: exit is at {chunk.exitHeight} (expected {spec.exit}).");
        Debug.Log($"[EndlessChunks] {spec.id} ({spec.name}) extracted: {chunk.length:0.##} u, ground {chunk.entryHeight:0.###} -> " +
                  $"{(chunk.exitIsOpen ? "gap after " : "")}{chunk.exitHeight:0.###}. {spec.source}");
        return chunk;
    }

    static void RefreshColliders(Tilemap tm)
    {
        tm.CompressBounds();
        var tc = tm.GetComponent<TilemapCollider2D>();
        if (tc) tc.ProcessTilemapChanges();
        var comp = tm.GetComponent<CompositeCollider2D>();
        if (comp) comp.GenerateGeometry();
    }

    /// Measures a workshop chunk as it is now (after any edits): length from its solid tiles (+ Exit Gap),
    /// entry / exit / spawn heights, and checks the rules. False = can't be saved.
    static bool Measure(EndlessChunk chunk, List<string> problems)
    {
        string id = chunk.name;
        var grid = chunk.GetComponentInChildren<Grid>(true);
        if (!grid) { problems.Add($"{id}: no Grid under the chunk; not saved."); return false; }
        float cell = grid.cellSize.x, gridY = grid.transform.localPosition.y;
        var maps = chunk.GetComponentsInChildren<Tilemap>(true);
        foreach (var tm in maps) RefreshColliders(tm);

        SolidColumns(maps, out int minCol, out int maxCol);
        if (maxCol < minCol) { problems.Add($"{id}: has no solid tiles; not saved."); return false; }
        if (minCol != 0) problems.Add($"{id}: its first solid column is {minCol}, not 0 (the entry must be at the chunk's left edge, x = 0).");

        chunk.length = (maxCol + 1) * cell + chunk.exitGap;
        chunk.entryHeight = GroundTop(maps, cell, gridY, 0);
        if (float.IsNaN(chunk.entryHeight)) { problems.Add($"{id}: no ground in its first column (the entry must be solid ground); not saved."); return false; }
        float groundExit = GroundTop(maps, cell, gridY, maxCol);
        chunk.exitIsOpen = chunk.exitGap > 0.001f || float.IsNaN(groundExit);
        chunk.exitHeight = chunk.exitIsOpen ? HighestTop(maps, cell, gridY, maxCol) : groundExit;

        foreach (int col in new[] { 0, 1, maxCol - 1, maxCol })
            if (col >= 0 && IsSlope(SurfaceTile(maps, col)))
                problems.Add($"{id}: column {col} is a slope; chunks should start and end on flat ground or a platform.");

        chunk.spawnPoint.x = Mathf.Clamp(chunk.spawnPoint.x, 0.5f * cell, (maxCol + 0.5f) * cell);
        float spawnY = GroundTop(maps, cell, gridY, Mathf.FloorToInt(chunk.spawnPoint.x / cell));
        chunk.spawnPoint.y = float.IsNaN(spawnY) ? chunk.entryHeight : spawnY;

        if (!chunk.templates) chunk.templates = chunk.transform.Find("Templates");
        var strays = chunk.GetComponentsInChildren<EnemyBase>(true).Select(e => e.transform)
                          .Concat(chunk.GetComponentsInChildren<Collectible>(true).Select(c => c.transform))
                          .Where(t => !chunk.templates || !t.IsChildOf(chunk.templates)).Select(t => t.name).ToList();
        if (strays.Count > 0)
            problems.Add($"{id}: enemies / collectibles outside Templates won't respawn when the chunk is reused " +
                         $"(move them under Templates): {string.Join(", ", strays)}");
        int enemies = chunk.templates ? chunk.templates.GetComponentsInChildren<EnemyBase>(true).Length : 0;
        int hazards = chunk.GetComponentsInChildren<Hazard>(true).Length;
        if (chunk.difficulty == ChunkDifficulty.Safe && enemies + hazards > 0)
            problems.Add($"{id}: marked Safe but has {enemies} enemies and {hazards} hazards.");
        EditorUtility.SetDirty(chunk);
        return true;
    }

    /// Saves a copy of the workshop chunk as its prefab (at x = 0, Templates inactive) and updates its definition.
    static ChunkDefinition SavePrefab(EndlessChunk chunk, bool log = true)
    {
        string id = chunk.name;
        var existingDef = LoadDef(id);
        if (EditedOutsideWorkshop(existingDef, workshopSavedBefore))
        {
            Debug.LogWarning($"[EndlessChunks] {id}: its prefab was edited directly, so the workshop's older copy was NOT " +
                             "saved over it. Run 'Fox Memory > Endless > Pull Prefab Edits into Workshop' to bring your prefab " +
                             "edits into the workshop (or delete the prefab file to let the workshop win).");
            return existingDef;
        }
        var copy = Object.Instantiate(chunk.gameObject);
        copy.name = id;
        copy.transform.SetParent(null, false);
        copy.transform.position = Vector3.zero;
        var c = copy.GetComponent<EndlessChunk>();
        if (c.templates) c.templates.gameObject.SetActive(false);
        foreach (var live in copy.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Live" && t.parent == copy.transform).ToList())
            Object.DestroyImmediate(live.gameObject);

        string prefabPath = $"{PrefabDir}/{id}.prefab";
        var prefabGo = PrefabUtility.SaveAsPrefabAsset(copy, prefabPath);
        Object.DestroyImmediate(copy);
        if (!prefabGo) { Debug.LogError($"[EndlessChunks] {id}: could not save {prefabPath}"); return null; }

        string defPath = $"{ChunkDir}/{id}.asset";
        var def = AssetDatabase.LoadAssetAtPath<ChunkDefinition>(defPath);
        if (!def)
        {
            def = ScriptableObject.CreateInstance<ChunkDefinition>();
            def.weight = 1f;
            def.minDifficultyLevel = chunk.difficulty == ChunkDifficulty.Hard ? 2 : chunk.difficulty == ChunkDifficulty.Medium ? 1 : 0;
            AssetDatabase.CreateAsset(def, defPath);
        }
        int enemies = chunk.templates ? chunk.templates.GetComponentsInChildren<EnemyBase>(true).Length : 0;
        int items = chunk.templates ? chunk.templates.GetComponentsInChildren<Collectible>(true).Length : 0;
        int hazards = chunk.GetComponentsInChildren<Hazard>(true).Length;
        def.id = id;
        def.zone = chunk.zone;
        def.difficulty = chunk.difficulty;
        def.source = chunk.source;
        def.prefab = prefabGo.GetComponent<EndlessChunk>();
        def.length = chunk.length;
        def.entryHeight = chunk.entryHeight;
        def.exitHeight = chunk.exitHeight;
        def.exitIsOpen = chunk.exitIsOpen;
        def.exitGap = chunk.exitGap;
        def.obstacleCount = enemies + hazards;
        def.collectibleCount = items;
        def.savedPrefabHash = FileHash(prefabPath);
        EditorUtility.SetDirty(def);
        if (log) Debug.Log($"[EndlessChunks] {id}: saved ({def.zone}, {def.difficulty}) {def.length:0.##} u, ground {def.entryHeight:0.###} -> " +
                           $"{(def.exitIsOpen ? "gap after " : "")}{def.exitHeight:0.###}, {enemies} enemies, {hazards} hazards, {items} collectibles.");
        return def;
    }

    // ================================================================ tile measurements
    static void SolidColumns(IEnumerable<Tilemap> maps, out int minCol, out int maxCol)
    {
        minCol = int.MaxValue;
        maxCol = int.MinValue;
        foreach (var tm in maps)
        {
            if (!tm.GetComponent<TilemapCollider2D>()) continue;
            foreach (var p in tm.cellBounds.allPositionsWithin)
                if (tm.HasTile(p)) { minCol = Mathf.Min(minCol, p.x); maxCol = Mathf.Max(maxCol, p.x); }
        }
    }

    static SortedSet<int> SolidRows(IEnumerable<Tilemap> maps, int column)
    {
        var rows = new SortedSet<int>();
        foreach (var tm in maps)
        {
            if (!tm.GetComponent<TilemapCollider2D>()) continue;
            var cb = tm.cellBounds;
            for (int y = cb.yMin; y < cb.yMax; y++)
                if (tm.HasTile(new Vector3Int(column, y, 0))) rows.Add(y);
        }
        return rows;
    }

    /// Ground surface (world y) at a chunk column: top of the solid run that starts at the bottom of the level.
    static float GroundTop(IEnumerable<Tilemap> maps, float cell, float gridY, int column)
    {
        var rows = SolidRows(maps, column);
        if (rows.Count == 0 || rows.Min > 0) return float.NaN;   // a pit (maybe with a platform above)
        int top = rows.Min;
        while (rows.Contains(top + 1)) top++;
        return (top + 1) * cell + gridY;
    }

    /// Top of the highest solid tile in a column (a platform's top if there is one).
    static float HighestTop(IEnumerable<Tilemap> maps, float cell, float gridY, int column)
    {
        var rows = SolidRows(maps, column);
        return rows.Count == 0 ? float.NaN : (rows.Max + 1) * cell + gridY;
    }

    /// The tile Foxy stands on at a column: top of the ground, or of the highest platform over a pit.
    static TileBase SurfaceTile(IEnumerable<Tilemap> maps, int column)
    {
        var rows = SolidRows(maps, column);
        if (rows.Count == 0) return null;
        int top = rows.Min > 0 ? rows.Max : rows.Min;
        if (rows.Min <= 0) while (rows.Contains(top + 1)) top++;
        foreach (var tm in maps)
            if (tm.GetComponent<TilemapCollider2D>() && tm.HasTile(new Vector3Int(column, top, 0))) return tm.GetTile(new Vector3Int(column, top, 0));
        return null;
    }

    /// A slope tile: its collider follows a physics outline with a slanted edge (Sunny Land tiles 11-14, 33...).
    /// Only a real slope counts: a slanted edge spanning at least half the tile's width and a quarter of its height
    /// (Sunny Land 11-14: 1 x 0.5 tile, 33: 1 x 1). Ground / platform end caps with small bevelled corners don't.
    static bool IsSlope(TileBase tile)
    {
        if (!(tile is Tile t) || !t.sprite || t.colliderType != Tile.ColliderType.Sprite) return false;
        Vector2 size = t.sprite.bounds.size;
        if (size.x <= 0f || size.y <= 0f) return false;
        var points = new List<Vector2>();
        for (int s = 0; s < t.sprite.GetPhysicsShapeCount(); s++)
        {
            points.Clear();
            t.sprite.GetPhysicsShape(s, points);
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Count];
                float dx = Mathf.Abs(a.x - b.x) / size.x, dy = Mathf.Abs(a.y - b.y) / size.y;
                if (dx >= 0.5f && dy >= 0.25f) return true;
            }
        }
        return false;
    }

    // ================================================================ fixing edges of chunks already in the workshop
    /// Chunks extracted before the "no slope at an edge" rule. Nothing is changed without your OK:
    ///   - a chunk is only looked at if the slope tile is still at its edge (if you fixed it by hand, it is left alone);
    ///   - a dialog lists exactly what would change (and any object that would be removed);
    ///   - "Keep my chunks as they are" changes nothing; "Fix these edges" first copies the workshop scene to
    ///     Assets/Endless/Backups/, then applies the changes (each one can also be undone with Ctrl/Cmd+Z);
    ///   - added columns only fill EMPTY cells: a tile you placed is never overwritten.
    ///   Meadow Start  ends on Level 1's 45-degree slope: Level 1 columns 23-25 (flat) are added after it.
    ///   Bridge Hollow starts on the slope up to the bridge: everything moves 12 tiles right, Level 1 columns
    ///                 244-255 (flat) are added in front.
    ///   Canopy Tunnel ends on a down-slope: the slope columns at its end are removed.
    static void FixEdgeSlopes(Scene ws, LevelSource[] levels)
    {
        var chunks = WorkshopChunks(ws).ToDictionary(c => c.name);
        var specs = Specs().ToDictionary(s => s.id);
        var l1 = levels[1];
        var plan = new List<(string text, Action apply)>();

        if (chunks.TryGetValue("sunny_meadow_start", out var ms) && EndsOnSlope(ms, out int msLast))
            plan.Add(($"Meadow Start ends on a slope: add 3 columns of flat Level 1 ground after its last column. " +
                      "Nothing of yours is moved or removed.", () =>
            {
                var b = new ChunkBuild(specs[ms.name], l1, ms);
                Undo.RegisterFullObjectHierarchyUndo(ms.gameObject, "Fix chunk edges");
                Stamp(b, 23, 25, msLast + 1);
                CopyObjects(b, 23, 26, msLast + 1);
            }));

        if (chunks.TryGetValue("sunny_bridge_hollow", out var bh) && StartsOnSlope(bh))
            plan.Add(("Bridge Hollow starts on a slope: move everything in it 12 tiles to the right (all together, so your " +
                      "edits keep their places relative to each other) and put 12 columns of flat Level 1 ground in front. " +
                      "Nothing is removed.", () =>
            {
                var b = new ChunkBuild(specs[bh.name], l1, bh);
                Undo.RegisterFullObjectHierarchyUndo(bh.gameObject, "Fix chunk edges");
                ShiftColumns(b, 12);
                Stamp(b, 244, 255, 0);
                CopyObjects(b, 244, 256, 0);
            }));

        if (chunks.TryGetValue("sunny_canopy_tunnel", out var ct) && EndsOnSlope(ct, out int ctLast))
        {
            var maps = ct.GetComponentsInChildren<Tilemap>(true).ToList();
            int keep = ctLast;
            while (keep > 0 && IsSlope(SurfaceTile(maps, keep))) keep--;
            var probe = new ChunkBuild(specs[ct.name], l1, ct);
            var doomed = ObjectsRightOf(probe, keep).Select(t => t.name).ToList();
            plan.Add(($"Canopy Tunnel ends on a slope: remove its last {ctLast - keep} column(s)" +
                      (doomed.Count > 0 ? $" and the objects standing there: {string.Join(", ", doomed)}." : ". No objects stand there."), () =>
            {
                var b = new ChunkBuild(specs[ct.name], l1, ct);
                Undo.RegisterFullObjectHierarchyUndo(ct.gameObject, "Fix chunk edges");
                TrimColumnsAfter(b, keep);
            }));
        }

        if (plan.Count == 0)
        {
            Debug.Log("[EndlessChunks] No workshop chunk starts or ends on a slope: nothing to fix, your chunks are untouched.");
            return;
        }
        string message = "These chunks in your workshop still start or end on a slope:\n\n- " +
                         string.Join("\n\n- ", plan.Select(p => p.text)) +
                         "\n\nIf you fix them, a backup of the workshop is saved first (Assets/Endless/Backups) and " +
                         "every change can be undone with Ctrl/Cmd+Z.";
        if (!EditorUtility.DisplayDialog("Fix chunk edges?", message, "Fix these edges", "Keep my chunks as they are"))
        {
            Debug.Log("[EndlessChunks] Edge fixes skipped: your chunks are unchanged. Saving will warn about the slopes; " +
                      "you can fix them by hand, or run '1. Extract Chunks to Workshop' again later.");
            return;
        }
        string backup = BackupWorkshop();
        foreach (var p in plan) p.apply();
        Debug.Log($"[EndlessChunks] Fixed {plan.Count} chunk edge(s). Backup of the workshop before the fix: {backup}\n- " +
                  string.Join("\n- ", plan.Select(p => p.text)));
    }

    /// Copies the saved workshop scene to Assets/Endless/Backups/ChunkWorkshop_<date-time>.unity.
    static string BackupWorkshop()
    {
        EnsureFolder(RootDir + "/Backups");
        string path = $"{RootDir}/Backups/ChunkWorkshop_{DateTime.Now:yyyyMMdd_HHmmss}.unity";
        if (!AssetDatabase.CopyAsset(WorkshopPath, path)) Debug.LogWarning($"[EndlessChunks] Could not write the backup {path}.");
        return path;
    }

    static bool EndsOnSlope(EndlessChunk c, out int lastCol)
    {
        var maps = c.GetComponentsInChildren<Tilemap>(true);
        SolidColumns(maps, out _, out lastCol);
        return lastCol >= 0 && IsSlope(SurfaceTile(maps, lastCol));
    }

    static bool StartsOnSlope(EndlessChunk c)
    {
        var maps = c.GetComponentsInChildren<Tilemap>(true);
        return IsSlope(SurfaceTile(maps, 0)) || IsSlope(SurfaceTile(maps, 1));
    }

    /// Every object in a chunk outside its Grid: the members of groups (Scenery, Hazards, Templates or a group you
    /// made), and objects placed directly under the chunk.
    static IEnumerable<Transform> ContentObjects(ChunkBuild b)
    {
        foreach (Transform child in b.root.transform)
        {
            if (child == b.grid || child.name == "Live") continue;
            bool isGroup = !child.GetComponent<Renderer>() && !child.GetComponent<Collider2D>() && !child.GetComponent<EnemyBase>() &&
                           !child.GetComponent<Collectible>() && !child.GetComponent<Hazard>();
            if (!isGroup) { yield return child; continue; }
            foreach (Transform member in child) yield return member;
        }
    }

    static List<Transform> ObjectsRightOf(ChunkBuild b, int lastKeptColumn)
    {
        float limit = b.root.transform.position.x + (lastKeptColumn + 1) * b.src.cell;
        return ContentObjects(b).Where(t => t.position.x >= limit).ToList();
    }

    /// Moves everything in the chunk `cols` tile columns to the right: all tiles of every tilemap, every object
    /// outside the Grid, and the spawn point.
    static void ShiftColumns(ChunkBuild b, int cols)
    {
        float dx = cols * b.src.cell;
        foreach (var tm in b.maps.Values)
        {
            var tiles = new List<TileChangeData>();
            foreach (var p in tm.cellBounds.allPositionsWithin)
                if (tm.HasTile(p))
                    tiles.Add(new TileChangeData(p + new Vector3Int(cols, 0, 0), tm.GetTile(p), tm.GetColor(p), tm.GetTransformMatrix(p)));
            tm.ClearAllTiles();
            foreach (var t in tiles) tm.SetTile(t, true);
        }
        foreach (var t in ContentObjects(b).ToList()) t.position += new Vector3(dx, 0f, 0f);
        var chunk = b.root.GetComponent<EndlessChunk>();
        chunk.spawnPoint.x += dx;
    }

    /// Removes every tile right of column `lastKept`, and the objects standing there (listed in the dialog first).
    static void TrimColumnsAfter(ChunkBuild b, int lastKept)
    {
        foreach (var tm in b.maps.Values)
            foreach (var p in tm.cellBounds.allPositionsWithin)
                if (p.x > lastKept && tm.HasTile(p)) tm.SetTile(p, null);
        foreach (var t in ObjectsRightOf(b, lastKept))
        {
            Debug.Log($"[EndlessChunks] {b.root.name}: removed {t.name} (it stood on the removed columns).");
            Undo.DestroyObjectImmediate(t.gameObject);
        }
    }

    // ================================================================ zones + report
    /// Zone lists = exactly the chunks in the workshop (a chunk deleted from the workshop leaves its zone).
    /// The zone entry chunk is only used to start the run (Sunny Land's Meadow Start).
    static void BuildZones(List<(EndlessChunk chunk, ChunkDefinition def)> saved, List<string> problems)
    {
        foreach (EndlessZone zone in Enum.GetValues(typeof(EndlessZone)))
        {
            string path = $"{ZoneDir}/{zone}.asset";
            var z = AssetDatabase.LoadAssetAtPath<ZoneDefinition>(path);
            if (!z) { z = ScriptableObject.CreateInstance<ZoneDefinition>(); AssetDatabase.CreateAsset(z, path); }
            z.zone = zone;
            z.displayName = zone == EndlessZone.SunnyLand ? "Sunny Land" : zone.ToString();
            var mine = saved.Where(t => t.chunk.zone == zone).ToList();
            z.chunks = mine.Select(t => t.def).ToList();
            var entries = mine.Where(t => t.chunk.zoneEntry).ToList();
            if (entries.Count > 1)
                problems.Add($"{zone}: {entries.Count} chunks are ticked as Zone Entry; the first one starts runs that begin in this zone.");
            z.entryChunk = entries.Count > 0 ? entries[0].def : null;
            if (zone == EndlessZone.SunnyLand && !z.entryChunk)
                problems.Add("Sunny Land has no Zone Entry chunk: the run has nothing to start with (tick Zone Entry on Meadow Start).");
            EditorUtility.SetDirty(z);
        }
    }

    /// For every chunk: how many chunks of its own zone can follow it at the same height / at all, and how many in
    /// the other zones (after the seam pit). A chunk nothing in its zone can follow simply ends its zone visit.
    static void ReportTransitions(List<ChunkDefinition> defs, List<string> problems)
    {
        var rules = new ChunkSelectionRules();
        var lines = new List<string>();
        foreach (var a in defs.OrderBy(d => d.zone).ThenBy(d => d.id))
        {
            var same = defs.Where(b => b != a && b.zone == a.zone).ToList();
            int level = same.Count(b => ChunkSelector.Fits(rules, a, b, false, out bool s) && s);
            int reach = same.Count(b => ChunkSelector.Fits(rules, a, b, false, out _));
            int other = defs.Count(b => b.zone != a.zone && ChunkSelector.Fits(rules, a, b, true, out _));
            lines.Add($"{a.id,-24} ends {(a.exitIsOpen ? $"on a gap from {a.exitHeight:0.###}" : $"on ground at {a.exitHeight:0.###}")}: " +
                      $"{level} same-height, {reach} reachable in its zone, {other} in other zones" +
                      (reach == 0 ? "  -> always ends its zone visit" : ""));
            if (reach == 0 && other == 0) problems.Add($"{a.id}: no chunk at all can follow it.");
        }
        Debug.Log("[EndlessChunks] What can follow each chunk:\n  " + string.Join("\n  ", lines));
    }

    // ================================================================ spec helpers
    class ChunkSpec
    {
        public string id, name, source;
        public EndlessZone zone;
        public ChunkDifficulty difficulty;
        public int level, widthCells;
        public int sourceX0 = -1;   // first level column of an extracted chunk (-1 for designed chunks)
        public float exitGap;       // empty space after the last column (the chunk ends with a gap to jump)
        public float entry, exit;
        public bool zoneEntry;
        public Action<ChunkBuild> build;
    }

    static ChunkSpec Extracted(string id, string name, EndlessZone zone, ChunkDifficulty difficulty, int level, int x0, int x1,
                               float entry, float exit, Action<ChunkBuild> fixes = null, bool zoneEntry = false) =>
        new ChunkSpec
        {
            id = id, name = name, zone = zone, difficulty = difficulty, level = level, widthCells = x1 - x0 + 1, sourceX0 = x0,
            entry = entry, exit = exit, zoneEntry = zoneEntry,
            source = $"Level {level}, tile columns {x0}-{x1} (extracted)",
            build = b =>
            {
                Stamp(b, x0, x1, 0);
                CopyObjects(b, x0, x1 + 1, 0f);
                fixes?.Invoke(b);
            },
        };

    static ChunkSpec Designed(string id, string name, EndlessZone zone, ChunkDifficulty difficulty, int level, int widthCells,
                              float entry, float exit, Action<ChunkBuild> build, bool zoneEntry = false, float exitGap = 0f) =>
        new ChunkSpec
        {
            id = id, name = name, zone = zone, difficulty = difficulty, level = level, widthCells = widthCells,
            entry = entry, exit = exit, zoneEntry = zoneEntry, build = build, exitGap = exitGap,
            source = $"Designed for Endless Mode from Level {level} tiles",
        };

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
