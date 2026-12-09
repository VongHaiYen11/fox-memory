using System;
using System.Collections.Generic;
using UnityEngine;

/// Endless Mode level streaming. Every frame (after the player and camera have moved) it:
///   - places the next chunk once the last one ends less than spawnAhead past the right edge of the view
///     (at most one per frame, so there is never a burst of work);
///   - recycles chunks that ended more than despawnBehind behind the left edge of the view and behind the chaser;
///   - moves an invisible wall and the camera's left limit to the start of the oldest chunk, so there is
///     never anything to see or walk into behind it.
/// Chunks are pooled per ChunkDefinition and all of them are created once at load, so nothing is built
/// mid-run. Which chunk comes next is ChunkSelector's job; this class only places, pools and removes.
[DefaultExecutionOrder(-50)]   // Awake before CameraFollow2D.Start, so the camera starts on the placed player
public class ChunkSpawner : MonoBehaviour
{
    [Header("Content")]
    public List<ZoneDefinition> zones = new List<ZoneDefinition>();
    [Tooltip("Start every run in a random zone (any zone with an entry chunk), with that zone's entry chunk. " +
             "Off = always Start Zone.")]
    public bool randomStartZone = true;
    [Tooltip("Zone the run starts in when Random Start Zone is off (or no zone has an entry chunk).")]
    public ZoneDefinition startZone;
    [Tooltip("First chunk of the run (empty = the start zone's entry chunk). Only used when Random Start Zone is off.")]
    public ChunkDefinition startChunk;
    public ChunkSelectionRules rules = new ChunkSelectionRules();
    [Tooltip("0 = a different run every time; anything else replays the same chunk order.")]
    public int seed;

    [Header("Scene")]
    public Transform player;
    public Camera viewCamera;
    [Tooltip("Optional: a chunk is not removed while the chaser is still above it.")]
    public Transform chaser;

    [Header("Streaming")]
    public float startX;
    [Tooltip("Keep chunks placed at least this far past the right edge of the view.")]
    public float spawnAhead = 12f;
    [Tooltip("Remove a chunk once it ends this far behind the left edge of the view (and the chaser).")]
    public float despawnBehind = 8f;
    [Tooltip("Invisible wall at the start of the oldest chunk, so Foxy can't run back into removed ground.")]
    public bool backWall = true;
    [Tooltip("Show the AUTO RUN button (and R key) in this scene: Foxy runs forward on their own until it is switched off.")]
    public bool autoRunButton = true;
    [Tooltip("Add the run screen (EndlessRun): distance counter, speed ramp, Game Over with best distance.")]
    public bool runScreen = true;
    public bool logChunks;

    /// Furthest Foxy has got from the start (world units).
    public float Distance { get; private set; }
    public int DistanceMeters => Mathf.FloorToInt(Distance);
    /// Chunks ending after this x are never recycled: the ground back to the last checkpoint (EndlessCheckpoints)
    /// stays placed so a pit fall can bring Foxy there. Until the first checkpoint, everything from the start stays.
    public float KeepFromX { get; set; } = float.NegativeInfinity;
    /// World x where the distance is 0 (Foxy's start).
    public float DistanceOriginX => distanceOriginX;
    public int DifficultyLevel => selector != null ? selector.DifficultyLevel(Distance) : 0;
    /// Zone of the chunk Foxy is in.
    public ZoneDefinition PlayerZone { get; private set; }
    /// Raised when Foxy enters a chunk of a different zone (and once at the start).
    public event Action<ZoneDefinition> ZoneChanged;

    /// A stretch of the run in one zone. It starts at the zone seam pit before its first chunk
    /// (seamStartX = left edge of that pit; -infinity for the first visit of the run).
    public struct ZoneVisit
    {
        public float seamStartX;
        public ZoneDefinition zone;
    }
    /// Zone visits from the oldest still near the camera to the newest placed (used by EndlessBackgrounds).
    public IReadOnlyList<ZoneVisit> ZoneVisits => visits;
    readonly List<ZoneVisit> visits = new List<ZoneVisit>();

    struct LiveChunk
    {
        public ChunkDefinition def;
        public ZoneDefinition zone;
        public EndlessChunk chunk;
    }

    readonly List<LiveChunk> live = new List<LiveChunk>();
    readonly Dictionary<ChunkDefinition, Stack<EndlessChunk>> pool = new Dictionary<ChunkDefinition, Stack<EndlessChunk>>();
    ChunkSelector selector;
    System.Random variantRng;   // for IChunkVariant (same seed = same run)
    Transform chunkRoot;
    CameraFollow2D follow;
    BoxCollider2D wall;
    bool announcedStart;
    FoxyController runner;
    float distanceOriginX;

    void Awake()
    {
        if (!viewCamera) viewCamera = Camera.main;
        if (!player)
        {
            var foxy = FindAnyObjectByType<FoxyController>();
            if (foxy) player = foxy.transform;
        }
        int runSeed = seed != 0 ? seed : Environment.TickCount;
        if (randomStartZone)
        {
            var entries = zones.FindAll(z => z && z.entryChunk && z.entryChunk.prefab);
            if (entries.Count > 0)
            {
                startZone = entries[new System.Random(runSeed).Next(entries.Count)];
                startChunk = null;   // its entry chunk
            }
        }
        if (!startZone && zones.Count > 0) startZone = zones[0];
        if (!startZone || !startZone.entryChunk || !viewCamera || !player)
        {
            Debug.LogError("[ChunkSpawner] Needs a start zone with an entry chunk, a camera and the player. " +
                           "Run Fox Memory > Endless > Build Chunks, then Create Endless Test Scene.");
            enabled = false;
            return;
        }
        follow = viewCamera.GetComponent<CameraFollow2D>();
        runner = player.GetComponent<FoxyController>();

        chunkRoot = new GameObject("Chunks").transform;
        chunkRoot.SetParent(transform, false);
        Prewarm();

        selector = new ChunkSelector(rules, zones, runSeed);
        variantRng = new System.Random(runSeed ^ 0x5f3759df);
        var first = selector.Start(startZone, startChunk);
        Place(first, startX);
        PlacePlayer();
        distanceOriginX = player.position.x;

        if (backWall)
        {
            var go = new GameObject("Back Wall");
            go.transform.SetParent(transform, false);
            wall = go.AddComponent<BoxCollider2D>();   // no Rigidbody2D: static and solid
            wall.size = new Vector2(1f, 200f);
        }
        UpdateLimits();
    }

    void Start()
    {
        if (runScreen && !FindAnyObjectByType<EndlessRun>())
        {
            var run = gameObject.AddComponent<EndlessRun>();
            run.spawner = this;
            run.player = player ? player.GetComponent<FoxyController>() : null;
        }
        if (runScreen && !FindAnyObjectByType<EndlessFlair>())
            gameObject.AddComponent<EndlessFlair>();   // zone banners, ambient particles, best-distance flag
        if (!FindAnyObjectByType<EndlessCheckpoints>())
            gameObject.AddComponent<EndlessCheckpoints>();   // a flag at every speed-up; pit falls come back to it
        if (autoRunButton && !FindAnyObjectByType<AutoRunToggle>())
            gameObject.AddComponent<AutoRunToggle>().player = player ? player.GetComponent<FoxyController>() : null;
        // Listeners (background, HUD...) subscribe in their Awake/OnEnable; tell them where the run begins.
        UpdatePlayerZone();
        announcedStart = true;
    }

    void LateUpdate()
    {
        if (selector == null || !player) return;
        if (!runner || !runner.IsDead)
            RecordDistance();

        float halfW = viewCamera.orthographicSize * viewCamera.aspect;
        float camX = viewCamera.transform.position.x;

        if (live[live.Count - 1].chunk.EndX < camX + halfW + spawnAhead) SpawnNext();

        float behind = camX - halfW - despawnBehind;
        if (chaser) behind = Mathf.Min(behind, chaser.position.x - despawnBehind);
        while (live.Count > 1 && live[0].chunk.EndX < Mathf.Min(behind, KeepFromX)) RecycleOldest();
        // Forget zone visits that ended well behind everything still placed.
        while (visits.Count > 1 && visits[1].seamStartX < live[0].chunk.StartX - 50f) visits.RemoveAt(0);

        UpdateLimits();
        if (announcedStart) UpdatePlayerZone();
    }

    internal void RecordDistance()
    {
        if (player)
            Distance = Mathf.Max(Distance, player.position.x - distanceOriginX);
    }

    // ------------------------------------------------------------------ placing / recycling
    void SpawnNext()
    {
        var pick = selector.Next(Distance);
        float x = live[live.Count - 1].chunk.EndX + (pick.newZone ? rules.zoneSeamGap : 0f);
        Place(pick, x);
    }

    void Place(ChunkPick pick, float x)
    {
        var chunk = Take(pick.chunk, x);   // reset, variant, colliders, fresh enemies / items (EndlessChunk.Activate)
        if (pick.newZone)
            visits.Add(new ZoneVisit { seamStartX = live.Count == 0 ? float.NegativeInfinity : x - rules.zoneSeamGap, zone = pick.zone });
        live.Add(new LiveChunk { def = pick.chunk, zone = pick.zone, chunk = chunk });
        if (logChunks)
            Debug.Log($"[Endless] + {pick.chunk.id} ({pick.chunk.difficulty}) at x {x:F1}{(pick.newZone ? $", new zone {pick.zone.displayName}" : "")} " +
                      $"| distance {Distance:F0}, level {DifficultyLevel}");
    }

    void RecycleOldest()
    {
        var oldest = live[0];
        live.RemoveAt(0);
        oldest.chunk.Deactivate();         // everything from this use goes at once, then hidden
        PoolFor(oldest.def).Push(oldest.chunk);
    }

    EndlessChunk Take(ChunkDefinition def, float x)
    {
        var stack = PoolFor(def);
        if (stack.Count > 0)
        {
            var c = stack.Pop();
            c.Activate(x, variantRng);
            return c;
        }
        if (logChunks) Debug.Log($"[Endless] Pool empty for {def.id}: creating another copy.");
        var fresh = Instantiate(def.prefab, new Vector3(x, 0f, 0f), Quaternion.identity, chunkRoot);
        fresh.Activate(x, variantRng);
        return fresh;
    }

    /// One inactive copy of every chunk, made at load.
    void Prewarm()
    {
        var all = new HashSet<ChunkDefinition>();
        foreach (var z in zones)
        {
            if (!z) continue;
            if (z.entryChunk) all.Add(z.entryChunk);
            foreach (var c in z.chunks) if (c) all.Add(c);
        }
        if (startChunk) all.Add(startChunk);
        foreach (var def in all)
        {
            if (!def.prefab) { Debug.LogWarning($"[ChunkSpawner] {def.name} has no prefab; it will be skipped."); continue; }
            var c = Instantiate(def.prefab, new Vector3(-10000f, 0f, 0f), Quaternion.identity, chunkRoot);
            c.name = def.prefab.name;
            c.gameObject.SetActive(false);
            PoolFor(def).Push(c);
        }
    }

    Stack<EndlessChunk> PoolFor(ChunkDefinition def)
    {
        if (!pool.TryGetValue(def, out var s)) pool[def] = s = new Stack<EndlessChunk>();
        return s;
    }

    // ------------------------------------------------------------------ player / limits
    /// Puts Foxy on the first chunk's spawn point (measured when the chunk was built, so this doesn't depend on
    /// the chunk's colliders already existing in the physics world on the first frame).
    void PlacePlayer()
    {
        var first = live[0].chunk;
        var pos = new Vector3(first.StartX + first.spawnPoint.x, first.spawnPoint.y + 0.05f, player.position.z);
        player.position = pos;
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb) { rb.position = pos; rb.linearVelocity = Vector2.zero; }
    }

    void UpdateLimits()
    {
        float left = live[0].chunk.StartX;
        if (follow) follow.SetLeftLimit(left);
        if (wall) wall.transform.position = new Vector3(left - wall.size.x * 0.5f, 0f, 0f);
    }

    void UpdatePlayerZone()
    {
        float px = player.position.x;
        ZoneDefinition z = live[0].zone;
        foreach (var c in live) if (px >= c.chunk.StartX) z = c.zone;
        if (z == PlayerZone) return;
        PlayerZone = z;
        if (logChunks) Debug.Log($"[Endless] Entered zone {z.displayName} at distance {Distance:F0}");
        ZoneChanged?.Invoke(z);
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        foreach (var c in live)
        {
            if (!c.chunk) continue;
            Gizmos.color = c.def.IsSafe ? new Color(0.3f, 1f, 0.4f, 0.5f) : new Color(1f, 0.8f, 0.2f, 0.5f);
            float mid = (c.def.entryHeight + c.def.exitHeight) * 0.5f;
            Gizmos.DrawWireCube(new Vector3(c.chunk.StartX + c.chunk.length * 0.5f, mid), new Vector3(c.chunk.length, 14f, 0f));
        }
    }
#endif
}
