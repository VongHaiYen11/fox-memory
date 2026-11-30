using UnityEngine;

/// Chunk workshop only: when Play starts, puts Foxy on the spawn point of the chunk chosen in Start At
/// (Fox Memory > Endless > Playtest Selected Chunk fills it in and presses Play). Falling into a pit reloads
/// the scene, which puts Foxy back at the same chunk.
[DefaultExecutionOrder(-50)]   // before CameraFollow2D.Start, so the camera starts on Foxy
public class ChunkWorkshopPlaytest : MonoBehaviour
{
    public EndlessChunk startAt;
    public Transform player;

    void Awake()
    {
        if (!startAt || !player) return;
        var pos = startAt.transform.position + (Vector3)startAt.spawnPoint + new Vector3(0f, 0.05f, 0f);
        pos.z = player.position.z;
        player.position = pos;
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb) { rb.position = pos; rb.linearVelocity = Vector2.zero; }
    }
}
