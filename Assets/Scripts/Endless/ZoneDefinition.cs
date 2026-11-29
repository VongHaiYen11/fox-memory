using System.Collections.Generic;
using UnityEngine;

/// An Endless Mode zone: the chunks that may appear in it, and the Safe chunk every visit starts with.
/// Chunks of different zones never mix; zones are separated by a short pit (ChunkSpawner.zoneSeamGap).
[CreateAssetMenu(menuName = "Fox Memory/Endless/Zone Definition", fileName = "Zone")]
public class ZoneDefinition : ScriptableObject
{
    public EndlessZone zone;
    public string displayName;
    [Tooltip("First chunk every time the run enters this zone (should be a Safe chunk).")]
    public ChunkDefinition entryChunk;
    [Tooltip("Every chunk that may appear in this zone (the entry chunk may be listed too).")]
    public List<ChunkDefinition> chunks = new List<ChunkDefinition>();
}
