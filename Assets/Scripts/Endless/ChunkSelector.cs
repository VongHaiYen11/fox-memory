using System;
using System.Collections.Generic;
using UnityEngine;

/// Tuning for ChunkSelector (shown on ChunkSpawner in the Inspector).
[Serializable]
public class ChunkSelectionRules
{
    [Header("Difficulty")]
    [Tooltip("Run distance (world units) at which difficulty levels 1, 2, 3 and 4 begin.")]
    public float[] levelDistances = { 150f, 400f, 800f, 1300f };
    [Tooltip("Weight multiplier per difficulty level (element 0 = level 0 ...). " +
             "X = Safe, Y = Easy, Z = Medium, W = Hard. 0 = never picked at that level.")]
    public Vector4[] difficultyBias =
    {
        new Vector4(0.6f, 1.0f, 0.0f, 0.0f),
        new Vector4(0.5f, 0.8f, 1.0f, 0.0f),
        new Vector4(0.4f, 0.5f, 1.0f, 0.8f),
        new Vector4(0.3f, 0.3f, 0.9f, 1.3f),
        new Vector4(0.2f, 0.25f, 0.9f, 1.6f),
    };
    [Tooltip("Chance per difficulty level that a breather (Safe / Easy chunk) follows a Hard chunk or a streak of " +
             "Medium / Hard ones. Lower deeper in the run, so hard chunks follow each other more and more often.")]
    public float[] breatherChance = { 1f, 1f, 0.8f, 0.5f, 0.25f };
    [Tooltip("This many Medium / Hard chunks in a row also call for a breather (see Breather Chance).")]
    public int challengeStreak = 2;

    [Header("Variety")]
    [Tooltip("A chunk can't come back while it is one of the last this-many chunks.")]
    public int noRepeatCount = 3;

    [Header("Joining chunks")]
    [Tooltip("When the previous chunk ends on ground, chunks starting at exactly that height are this many times " +
             "more likely (preferred, not required).")]
    public float sameHeightBonus = 4f;
    [Tooltip("Highest the next chunk's start may be above the previous chunk's end (Foxy jumps 3.54).")]
    public float maxStepUp = 2.5f;
    [Tooltip("Deepest the next chunk's start may be below the previous chunk's end.")]
    public float maxDrop = 6f;
    [Tooltip("Widest gap allowed when a chunk ends with a gap after its last platform / ground.")]
    public float maxJumpGap = 3f;

    [Header("Zones")]
    [Tooltip("Pit between chunks of different zones (their tiles can't touch).")]
    public float zoneSeamGap = 2f;
    [Tooltip("A zone visit lasts at least this many chunks before it may switch...")]
    public int minZoneChunks = 2;
    [Tooltip("...and switches for sure after this many.")]
    public int maxZoneChunks = 7;
    [Tooltip("Chance after each chunk (once the minimum is reached) to switch to a random other zone.")]
    [Range(0f, 1f)] public float zoneSwitchChance = 0.3f;
}

public struct ChunkPick
{
    public ChunkDefinition chunk;
    public ZoneDefinition zone;
    /// First chunk of a new zone visit (ChunkSpawner leaves the zone seam pit before it).
    public bool newZone;
}

/// Decides which chunk comes next. Knows nothing about the scene; ChunkSpawner does the placing.
///   - Zones: after each chunk (from minZoneChunks on) there is a zoneSwitchChance to jump to a random OTHER zone,
///     always after maxZoneChunks, and also whenever nothing in the current zone can follow. The new zone's first
///     chunk is an ordinary random pick (no forced Safe chunk).
///   - Joining: a chunk ending on ground prefers a next chunk starting at the same height; other heights are allowed
///     within maxStepUp / maxDrop. A chunk ending on a gap / platform (or the zone seam) only needs a reachable next start.
///   - Never one of the last noRepeatCount chunks; difficulty gated by distance; breathers after Hard chunks become
///     less certain the deeper the run goes.
///   - If no chunk passes every rule, the rules are relaxed step by step, so the run never gets stuck.
public class ChunkSelector
{
    readonly ChunkSelectionRules rules;
    readonly List<ZoneDefinition> zones;
    readonly System.Random rng;
    readonly List<ChunkDefinition> recent = new List<ChunkDefinition>();
    readonly List<(ChunkDefinition chunk, ZoneDefinition zone)> candidates = new List<(ChunkDefinition, ZoneDefinition)>();
    readonly List<float> weights = new List<float>();

    ZoneDefinition zone;
    int zoneCount, challengeRun;

    public ZoneDefinition Zone => zone;
    public ChunkDefinition Last => recent.Count > 0 ? recent[recent.Count - 1] : null;

    public ChunkSelector(ChunkSelectionRules rules, IEnumerable<ZoneDefinition> zones, int seed)
    {
        this.rules = rules ?? new ChunkSelectionRules();
        this.zones = new List<ZoneDefinition>();
        foreach (var z in zones) if (z) this.zones.Add(z);
        rng = new System.Random(seed);
    }

    /// 0 at the start, +1 at each of rules.levelDistances.
    public int DifficultyLevel(float distance)
    {
        int level = 0;
        if (rules.levelDistances != null)
            foreach (var d in rules.levelDistances) if (distance >= d) level++;
        return level;
    }

    /// First chunk of the run: the start zone's entry chunk (or the given one).
    public ChunkPick Start(ZoneDefinition startZone, ChunkDefinition startChunk = null)
    {
        zone = startZone;
        zoneCount = 0;
        return Commit(startChunk ? startChunk : startZone.entryChunk, startZone);
    }

    public ChunkPick Next(float distance)
    {
        int level = DifficultyLevel(distance);
        bool breather = Last && (Last.difficulty == ChunkDifficulty.Hard || challengeRun >= rules.challengeStreak)
                        && rng.NextDouble() < At(rules.breatherChance, level, 1f);
        bool wantSwitch = zones.Count > 1 && (zoneCount >= rules.maxZoneChunks ||
                          (zoneCount >= rules.minZoneChunks && rng.NextDouble() < rules.zoneSwitchChance));

        // 1. the planned move: stay in this zone, or switch to another one
        var pick = wantSwitch ? Pick(otherZones: true, level, breather) : Pick(otherZones: false, level, breather);
        // 2. that wasn't possible: try the other option (this is how a dead end turns into a zone change)
        if (!pick.chunk) pick = wantSwitch ? Pick(otherZones: false, level, breather) : Pick(otherZones: true, level, breather);
        // 3. still nothing: allow repeats and any difficulty, anywhere, as long as the next start can be reached
        if (!pick.chunk) pick = Pick(otherZones: false, level, false, relaxed: true);
        if (!pick.chunk) pick = Pick(otherZones: true, level, false, relaxed: true);
        if (!pick.chunk)
        {
            Debug.LogWarning($"[ChunkSelector] Nothing can follow {(Last ? Last.id : "nothing")}; placing {zone.name}'s first chunk anyway.");
            pick = (zone.entryChunk ? zone.entryChunk : zone.chunks[0], zone);
        }
        return Commit(pick.chunk, pick.zone);
    }

    /// Can `next` follow `prev`? seam = a zone change (the seam pit lies between them).
    /// sameHeight = prev ends on ground and next starts at exactly that height (the preferred join).
    public static bool Fits(ChunkSelectionRules r, ChunkDefinition prev, ChunkDefinition next, bool seam, out bool sameHeight)
    {
        sameHeight = false;
        if (!prev || !next) { sameHeight = true; return true; }
        const float eps = 0.01f;
        float step = next.entryHeight - prev.exitHeight;
        if (step > r.maxStepUp + eps || -step > r.maxDrop + eps) return false;
        bool open = prev.exitIsOpen || seam;
        if (open)
        {
            float gap = (prev.exitIsOpen ? prev.exitGap : 0f) + (seam ? r.zoneSeamGap : 0f);
            if (gap > r.maxJumpGap + (seam ? r.zoneSeamGap : 0f) + eps) return false;
        }
        sameHeight = !open && Mathf.Abs(step) < eps;
        return true;
    }

    (ChunkDefinition chunk, ZoneDefinition zone) Pick(bool otherZones, int level, bool breather, bool relaxed = false)
    {
        if (breather)
        {
            var easy = Choose(otherZones, level, onlyBreathers: true, relaxed);
            if (easy.chunk) return easy;
        }
        return Choose(otherZones, level, onlyBreathers: false, relaxed);
    }

    (ChunkDefinition chunk, ZoneDefinition zone) Choose(bool otherZones, int level, bool onlyBreathers, bool relaxed)
    {
        candidates.Clear();
        weights.Clear();
        float total = 0f;
        Vector4 bias = At(rules.difficultyBias, level, new Vector4(1f, 1f, 1f, 1f));
        foreach (var z in zones)
        {
            if (otherZones ? z == zone : z != zone) continue;
            foreach (var c in z.chunks)
            {
                if (!c || !c.prefab) continue;
                if (onlyBreathers && c.difficulty > ChunkDifficulty.Easy) continue;
                if (!relaxed && (IsRecent(c) || c.minDifficultyLevel > level)) continue;
                if (relaxed && c == Last) continue;
                if (!Fits(rules, Last, c, otherZones, out bool same)) continue;
                float w = c.weight * (onlyBreathers || relaxed ? 1f : Bias(bias, c.difficulty));
                if (same) w *= rules.sameHeightBonus;
                if (w <= 0f) continue;
                candidates.Add((c, z));
                weights.Add(w);
                total += w;
            }
        }
        if (candidates.Count == 0) return (null, null);
        double r = rng.NextDouble() * total;
        for (int i = 0; i < candidates.Count; i++)
        {
            r -= weights[i];
            if (r <= 0) return candidates[i];
        }
        return candidates[candidates.Count - 1];
    }

    bool IsRecent(ChunkDefinition c)
    {
        int from = Mathf.Max(0, recent.Count - rules.noRepeatCount);
        for (int i = from; i < recent.Count; i++) if (recent[i] == c) return true;
        return false;
    }

    ChunkPick Commit(ChunkDefinition c, ZoneDefinition z)
    {
        bool newZone = z != zone || recent.Count == 0;
        if (z != zone) { zone = z; zoneCount = 0; }
        recent.Add(c);
        if (recent.Count > 16) recent.RemoveAt(0);
        zoneCount++;
        challengeRun = c && c.difficulty >= ChunkDifficulty.Medium ? challengeRun + 1 : 0;
        return new ChunkPick { chunk = c, zone = zone, newZone = newZone };
    }

    static T At<T>(T[] values, int index, T fallback) =>
        values == null || values.Length == 0 ? fallback : values[Mathf.Clamp(index, 0, values.Length - 1)];

    static float Bias(Vector4 b, ChunkDifficulty d) =>
        d == ChunkDifficulty.Safe ? b.x : d == ChunkDifficulty.Easy ? b.y : d == ChunkDifficulty.Medium ? b.z : b.w;
}
