using UnityEngine;

public enum CollectibleType { Cherry, Gem, Memory }

/// A cherry, gem or memory item (rose, puzzle piece, watering can). Needs a trigger collider; picked up when Foxy touches it.
public class Collectible : MonoBehaviour
{
    public CollectibleType type;
    public Sprite[] pickupFx;
    public float pickupFxFps = 14f;

    bool taken;

    /// False while an item an enemy dropped is still popping out (DroppedItem): it spawns right where Foxy is,
    /// so without this it was picked up on the spot, before it could be seen.
    [System.NonSerialized] public bool canTake = true;

    void OnTriggerEnter2D(Collider2D other) => TryTake(other);
    void OnTriggerStay2D(Collider2D other) => TryTake(other);   // Foxy still standing on it when it becomes takeable

    void TryTake(Collider2D other)
    {
        if (taken || !canTake) return;
        var player = other.GetComponentInParent<FoxyController>();
        if (player == null || player.IsDead) return;
        taken = true;

        var sr = GetComponent<SpriteRenderer>();
        var kind = type == CollectibleType.Memory
            ? LevelCollectibles.Identify(name, sr != null ? sr.sprite?.name : null)
            : CollectibleKind.Secret;
        GameSession.Collect(type, kind);
        GameAudio.Play(type == CollectibleType.Memory ? Sfx.PowerUp : Sfx.Coin);
        SpriteFx.Spawn(pickupFx, GetComponent<Collider2D>().bounds.center, pickupFxFps, sr ? sr.sortingOrder + 1 : 30);
        Destroy(gameObject);
    }
}
