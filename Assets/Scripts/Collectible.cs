using UnityEngine;

public enum CollectibleType { Cherry, Gem, Memory }

/// A cherry, gem or memory item (rose, puzzle piece, watering can). Needs a trigger collider; picked up when Foxy touches it.
public class Collectible : MonoBehaviour
{
    public CollectibleType type;
    public Sprite[] pickupFx;
    public float pickupFxFps = 14f;

    bool taken;

    void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponentInParent<FoxyController>();
        if (taken || player == null || player.IsDead) return;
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
