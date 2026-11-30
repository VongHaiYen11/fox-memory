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
        if (taken || other.GetComponentInParent<FoxyController>() == null) return;
        taken = true;
        GameSession.Collect(type);

        var sr = GetComponent<SpriteRenderer>();
        SpriteFx.Spawn(pickupFx, GetComponent<Collider2D>().bounds.center, pickupFxFps, sr ? sr.sortingOrder + 1 : 30);
        Destroy(gameObject);
    }
}
