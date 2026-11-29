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
    public ZoneDefinition startZone;
    [Tooltip("First chunk of the run (empty = the start zone's entry chunk).")]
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
    public bool logChunks;

    /// Furthest Foxy has got from the start (world units).
    public float Distance { get; private set; }
    public int DifficultyLevel => selector != null ? selector.DifficultyLevel(Distance) : 0;
    /// Zone of the chunk Foxy is in.
    public ZoneDefinition PlayerZone { get; private set; }
    /// Raised when Foxy enters a chunk of a different zone (and once at the start).
    public event Action<ZoneDefinition> ZoneChanged;

    struct LiveChunk
    {
        public ChunkDefinition def;
        public ZoneDefinition zone;
        public EndlessChunk chunk;
    }

    readonly List<LiveChunk> live = new List<LiveChunk>();
    readonly Dictionary<ChunkDefinition, Stack<EndlessChunk>> pool = new Dictionary<ChunkDefinition, Stack<EndlessChunk>>();
    ChunkSelector selector;
    Transform chunkRoot;
    CameraFollow2D follow;
    BoxCollider2D wall;
    bool announcedStart;

    void Awake()
    {
        if (!viewCamera) viewCamera = Camera.main;
        if (!player)
        {
            var foxy = FindAnyObjectByType<FoxyController>();
            if (foxy) player = foxy.transform;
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

        chunkRoot = new GameObject("Chunks").transform;
        chunkRoot.SetParent(transform, false);
        Prewarm();

        selector = new ChunkSelector(rules, zones, seed != 0 ? seed : Environment.TickCount);
        var first = selector.Start(startZone, startChunk);
        Place(first, startX);
        PlacePlayer();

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
        // Listeners (background, HUD...) subscribe in their Awake/OnEnable; tell them where the run begins.
        UpdatePlayerZone();
        announcedStart = true;
    }

    void LateUpdate()
    {
        if (selector == null || !player) return;
        Distance = Mathf.Max(Distance, player.position.x - startX);

        float halfW = viewCamera.orthographicSize * viewCamera.aspect;
        float camX = viewCamera.transform.position.x;

        if (live[live.Count - 1].chunk.EndX < camX + halfW + spawnAhead) SpawnNext();

        float behind = camX - halfW - despawnBehind;
        if (chaser) behind = Mathf.Min(behind, chaser.position.x - despawnBehind);
        while (live.Count > 1 && live[0].chunk.EndX < behind) RecycleOldest();

        UpdateLimits();
        if (announcedStart) UpdatePlayerZone();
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
        var chunk = Take(pick.chunk, x);
        chunk.SpawnContents();
        live.Add(new LiveChunk { def = pick.chunk, zone = pick.zone, chunk = chunk });
        if (logChunks)
            Debug.Log($"[Endless] + {pick.chunk.id} ({pick.chunk.difficulty}) at x {x:F1}{(pick.newZone ? $", new zone {pick.zone.displayName}" : "")} " +
                      $"| distance {Distance:F0}, level {DifficultyLevel}");
    }

    void RecycleOldest()
    {
        var oldest = live[0];
        live.RemoveAt(0);
        oldest.chunk.ClearContents();
        oldest.chunk.gameObject.SetActive(false);
        PoolFor(oldest.def).Push(oldest.chunk);
    }

    EndlessChunk Take(ChunkDefinition def, float x)
    {
        var stack = PoolFor(def);
        if (stack.Count > 0)
        {
            var c = stack.Pop();
            c.Place(x);                     // move while inactive: its static colliders appear in the new spot
            c.gameObject.SetActive(true);
            return c;
        }
        if (logChunks) Debug.Log($"[Endless] Pool empty for {def.id}: creating another copy.");
        return Instantiate(def.prefab, new Vector3(x, 0f, 0f), Quaternion.identity, chunkRoot);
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
