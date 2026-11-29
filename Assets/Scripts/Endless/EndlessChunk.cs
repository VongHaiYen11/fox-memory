using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// Optional per-placement change to a chunk (put a MonoBehaviour implementing this on the chunk root): e.g. swap
/// some tiles, open or close a gap, move a prop. Called every time the chunk is taken from the pool, AFTER the chunk
/// has been reset to its prefab state. Return true if tiles changed, so the colliders are rebuilt.
public interface IChunkVariant
{
    bool Apply(EndlessChunk chunk, System.Random rng);
}

/// Root of an Endless Mode chunk. Lives in Assets/Endless/ChunkWorkshop.unity while it is reviewed / edited,
/// and becomes a prefab with Fox Memory > Endless > Save / Apply workshop chunks.
/// The entry edge is at local x = 0 and the exit edge at local x = length. Chunks are only ever moved
/// sideways, so entryHeight / exitHeight are world heights of the ground surface at those edges.
///
/// Pool lifecycle (ChunkSpawner calls Activate when it takes a chunk from the pool, Deactivate when it returns it):
///   1. Reset    - remove everything left from the previous use (enemies, items, anything added to the chunk),
///                 put every tile / prop back exactly as in the prefab.
///   2. Variant  - apply any IChunkVariant on the chunk root (none on the current chunks: each variant is its own prefab).
///   3. Colliders- rebuilt when tiles changed (by a variant now, or by the reset of the previous variant).
///   4. Spawn    - fresh enemies and collectibles from the Templates (stomping / picking up destroys them).
///   5. Check    - nothing from the previous use is left: Live holds only this placement's objects.
public class EndlessChunk : MonoBehaviour
{
    public float length;
    public float entryHeight;
    public float exitHeight;
    [Tooltip("Empty space (world units) after the chunk's last tile column: the chunk ends with a gap to jump. " +
             "0 = it ends on its last column. Length includes it.")]
    [Min(0f)] public float exitGap;
    [Tooltip("Measured: the chunk ends with a gap or on a platform (Exit Height = top of what Foxy jumps from).")]
    public bool exitIsOpen;
    [Tooltip("Where Foxy stands when the run starts in this chunk (local; feet on the ground).")]
    public Vector2 spawnPoint;
    [Tooltip("Child holding the enemy / collectible templates (active in the workshop, inactive in the prefab).")]
    public Transform templates;

    [Header("Workshop (copied to the ChunkDefinition when saved)")]
    public EndlessZone zone;
    public ChunkDifficulty difficulty = ChunkDifficulty.Easy;
    [Tooltip("Every visit to the zone starts with this chunk (one Safe chunk per zone).")]
    public bool zoneEntry;
    [TextArea] public string source;

    Transform live;
    bool captured;
    readonly HashSet<Transform> baselineChildren = new HashSet<Transform>();
    readonly List<(Transform t, Vector3 pos, Quaternion rot, Vector3 scale, bool active)> baselineObjects =
        new List<(Transform, Vector3, Quaternion, Vector3, bool)>();
    Dictionary<Tilemap, List<TileChangeData>> baselineTiles;   // taken only before a variant first changes tiles
    bool tilesChanged, collidersDirty;
    IChunkVariant[] variants;

    public float StartX => transform.position.x;
    public float EndX => transform.position.x + length;
    /// The objects spawned for the current placement (enemies, collectibles).
    public Transform Live => live;

    void Awake() => CaptureBaseline();

    // ------------------------------------------------------------------ pool lifecycle
    /// Taken from the pool: reset, apply variant, rebuild colliders if needed, spawn, at world x = startX.
    public void Activate(float startX, System.Random rng)
    {
        CaptureBaseline();
        Place(startX);                      // moved while inactive: its static colliders appear in the new spot
        ResetState();                       // 1
        if (!gameObject.activeSelf) gameObject.SetActive(true);

        if (variants.Length > 0)            // 2
        {
            if (baselineTiles == null) baselineTiles = SnapshotTiles();
            foreach (var v in variants) if (v.Apply(this, rng)) { tilesChanged = true; collidersDirty = true; }
        }
        if (collidersDirty) RebuildColliders();   // 3
        SpawnContents();                    // 4
        CheckClean();                       // 5
    }

    /// Returned to the pool: everything from this use goes immediately, then the chunk is hidden.
    public void Deactivate()
    {
        ClearContents();
        gameObject.SetActive(false);
    }

    /// Puts the entry edge at world x = startX (y stays 0: heights are never shifted).
    public void Place(float startX) => transform.position = new Vector3(startX, 0f, 0f);

    /// Fresh copies of every template, at the template's position in the chunk.
    public void SpawnContents()
    {
        ClearContents();
        if (!templates) return;
        EnsureLive();
        foreach (Transform t in templates)
            Instantiate(t.gameObject, t.position, t.rotation, live).name = t.name;
    }

    /// Removes whatever is still alive from the last placement (enemies not stomped, items not taken). They are hidden
    /// at once (not only at the end of the frame), so nothing from the previous use can be seen or touched.
    public void ClearContents()
    {
        if (!live) return;
        for (int i = live.childCount - 1; i >= 0; i--)
        {
            var go = live.GetChild(i).gameObject;
            go.SetActive(false);
            go.transform.SetParent(null, false);
            Destroy(go);
        }
    }

    // ------------------------------------------------------------------ reset
    /// Remembers the chunk exactly as it comes from the prefab (once, before its first use).
    void CaptureBaseline()
    {
        if (captured) return;
        captured = true;
        variants = GetComponents<IChunkVariant>();
        foreach (Transform child in transform) baselineChildren.Add(child);
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t == transform || (templates && t.IsChildOf(templates))) continue;
            baselineObjects.Add((t, t.localPosition, t.localRotation, t.localScale, t.gameObject.activeSelf));
        }
    }

    void ResetState()
    {
        ClearContents();
        // Anything added directly under the chunk during the last use (not part of the prefab) goes.
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (child == live || baselineChildren.Contains(child)) continue;
            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
        // Every prop / tilemap object back where, and as, it was in the prefab (only touched if it changed).
        for (int i = baselineObjects.Count - 1; i >= 0; i--)
        {
            var (t, pos, rot, scale, active) = baselineObjects[i];
            if (!t) { baselineObjects.RemoveAt(i); continue; }   // destroyed during play: can't come back
            if (t.localPosition != pos) t.localPosition = pos;
            if (t.localRotation != rot) t.localRotation = rot;
            if (t.localScale != scale) t.localScale = scale;
            if (t.gameObject.activeSelf != active) t.gameObject.SetActive(active);
        }
        // Tiles changed by last placement's variant: back to the prefab's tiles; colliders rebuilt in step 3.
        if (tilesChanged && baselineTiles != null)
        {
            foreach (var kv in baselineTiles)
            {
                if (!kv.Key) continue;
                kv.Key.ClearAllTiles();
                foreach (var tile in kv.Value) kv.Key.SetTile(tile, true);
            }
            tilesChanged = false;
            collidersDirty = true;
        }
    }

    Dictionary<Tilemap, List<TileChangeData>> SnapshotTiles()
    {
        var snap = new Dictionary<Tilemap, List<TileChangeData>>();
        foreach (var tm in GetComponentsInChildren<Tilemap>(true))
        {
            var list = new List<TileChangeData>();
            foreach (var p in tm.cellBounds.allPositionsWithin)
                if (tm.HasTile(p)) list.Add(new TileChangeData(p, tm.GetTile(p), tm.GetColor(p), tm.GetTransformMatrix(p)));
            snap[tm] = list;
        }
        return snap;
    }

    void RebuildColliders()
    {
        foreach (var tc in GetComponentsInChildren<TilemapCollider2D>(true)) tc.ProcessTilemapChanges();
        foreach (var cc in GetComponentsInChildren<CompositeCollider2D>(true)) cc.GenerateGeometry();
        collidersDirty = false;
    }

    void CheckClean()
    {
        int expected = templates ? templates.childCount : 0;
        if (live && live.childCount != expected)
            Debug.LogWarning($"[EndlessChunk] {name}: {live.childCount} live objects after spawning, expected {expected}.", this);
    }

    void EnsureLive()
    {
        if (live) return;
        live = new GameObject("Live").transform;
        live.SetParent(transform, false);
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        Vector3 p = transform.position;
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.9f);
        Gizmos.DrawLine(new Vector3(p.x, entryHeight - 3f), new Vector3(p.x, entryHeight + 3f));
        Gizmos.DrawSphere(new Vector3(p.x, entryHeight), 0.15f);
        Gizmos.color = new Color(1f, 0.35f, 0.2f, 0.9f);
        Gizmos.DrawLine(new Vector3(p.x + length, exitHeight - 3f), new Vector3(p.x + length, exitHeight + 3f));
        Gizmos.DrawSphere(new Vector3(p.x + length, exitHeight), 0.15f);

        // Label above the chunk (workshop / prefab view, not while a run is streaming chunks).
        if (Application.isPlaying) return;
        Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
        Gizmos.DrawWireCube(new Vector3(p.x + length * 0.5f, 7.5f), new Vector3(length, 17f, 0f));
        var style = new GUIStyle(UnityEditor.EditorStyles.boldLabel) { normal = { textColor = Color.white } };
        UnityEditor.Handles.Label(new Vector3(p.x + 0.3f, 16.5f),
            $"{name}\n{zone} · {difficulty}{(zoneEntry ? " · ZONE ENTRY" : "")}\nentry {entryHeight:0.###} → exit {exitHeight:0.###} · {length:0.##} u",
            style);
    }
#endif
}
