using UnityEngine;

/// Root of an Endless Mode chunk. Lives in Assets/Endless/ChunkWorkshop.unity while it is reviewed / edited,
/// and becomes a prefab with Fox Memory > Endless > Save Workshop Chunks as Prefabs.
/// The entry edge is at local x = 0 and the exit edge at local x = length. Chunks are only ever moved
/// sideways, so entryHeight / exitHeight are world heights of the ground surface at those edges.
/// Tiles, scenery and hazards are part of the prefab and are reused as they are. Enemies and collectibles
/// are kept as templates under an inactive "Templates" child and copied into "Live" every time the chunk
/// is placed: stomping an enemy or picking up a cherry destroys that object, so it can't simply be re-enabled.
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

    public float StartX => transform.position.x;
    public float EndX => transform.position.x + length;

    /// Puts the entry edge at world x = startX (y stays 0: heights are never shifted).
    public void Place(float startX) => transform.position = new Vector3(startX, 0f, 0f);

    /// Fresh copies of every template, at the template's position in the chunk.
    public void SpawnContents()
    {
        ClearContents();
        if (!templates) return;
        if (!live)
        {
            live = new GameObject("Live").transform;
            live.SetParent(transform, false);
        }
        foreach (Transform t in templates)
            Instantiate(t.gameObject, t.position, t.rotation, live).name = t.name;
    }

    /// Removes whatever is still alive from the last placement (enemies not stomped, items not taken).
    public void ClearContents()
    {
        if (!live) return;
        for (int i = live.childCount - 1; i >= 0; i--) Destroy(live.GetChild(i).gameObject);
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
