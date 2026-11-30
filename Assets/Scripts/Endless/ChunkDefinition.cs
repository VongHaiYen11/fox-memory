using UnityEngine;

/// One Endless Mode chunk variant: the prefab to place, plus the data ChunkSelector uses to pick it.
/// Made and kept up to date by Fox Memory > Endless > Save Workshop Chunks as Prefabs. Saving again refreshes
/// zone, difficulty (both set on the chunk in the workshop) and the measured fields; weight and minimum level
/// are tuned here and kept.
[CreateAssetMenu(menuName = "Fox Memory/Endless/Chunk Definition", fileName = "Chunk")]
public class ChunkDefinition : ScriptableObject
{
    [Header("Identity")]
    public string id;
    public EndlessZone zone;
    [Tooltip("Where the chunk comes from (campaign level + tile columns, or 'designed').")]
    [TextArea] public string source;

    [Header("Selection")]
    public ChunkDifficulty difficulty = ChunkDifficulty.Easy;
    [Tooltip("Relative chance of being picked among the chunks that are allowed right now.")]
    [Min(0f)] public float weight = 1f;
    [Tooltip("Run difficulty level (0-3, rises with distance) needed before this chunk can appear.")]
    [Range(0, 3)] public int minDifficultyLevel;

    [Header("Measured when the workshop chunk is saved")]
    public EndlessChunk prefab;
    [Tooltip("World units from entry to exit.")]
    public float length;
    [Tooltip("Entry: ground surface height (world y) at the left edge. Exit: ground height at the right edge, or " +
             "(Exit Is Open) the top of the last platform / ground Foxy jumps from.")]
    public float entryHeight, exitHeight;
    [Tooltip("The chunk ends with a gap or on a platform over a gap (not on ground at its right edge).")]
    public bool exitIsOpen;
    [Tooltip("Width of that gap at the end of the chunk.")]
    public float exitGap;
    [Tooltip("Enemies + hazards.")]
    public int obstacleCount;
    public int collectibleCount;

    /// Fingerprint of the prefab as the workshop last wrote it. If the prefab file no longer matches, it was edited
    /// directly: saving the workshop won't overwrite it (use Pull Prefab Edits into Workshop first).
    [HideInInspector] public string savedPrefabHash;

    public bool IsSafe => difficulty == ChunkDifficulty.Safe;
}
