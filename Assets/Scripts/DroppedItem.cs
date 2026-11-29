using System.Collections.Generic;
using UnityEngine;

/// Added at runtime to an item an enemy drops (ItemCarrier). The item pops up, falls onto the
/// ground or platform below and then stays there, bobbing, twinkling and blinking until it is picked up.
/// If there is nothing below (the enemy was over a pit) it stays floating where it popped out,
/// so the item can never be lost.
public class DroppedItem : MonoBehaviour
{
    public float popHeight = 1.5f;
    public float gravity = 30f;
    [Tooltip("Gap between the bottom of the item and the ground it lands on.")]
    public float restGap = 0.3f;
    public float pixelsPerUnit = 16f;

    PickupHighlight highlight;
    Vector3 pos;
    float vy, restY;
    bool landed;

    static readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(16);

    void Awake()
    {
        highlight = GetComponent<PickupHighlight>();
        if (highlight) highlight.enabled = false;   // it starts bobbing once it has landed

        pos = transform.position;
        vy = Mathf.Sqrt(2f * gravity * popHeight);
        restY = FindRestY();
    }

    float FindRestY()
    {
        var sr = GetComponent<SpriteRenderer>();
        float half = sr && sr.sprite ? sr.sprite.bounds.extents.y : 0.6f;
        var filter = new ContactFilter2D { useTriggers = false };
        int n = Physics2D.Raycast(pos, Vector2.down, filter, hits, 40f);
        float best = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            var c = hits[i].collider;
            if (c.GetComponentInParent<EnemyBase>() || c.GetComponentInParent<FoxyController>()) continue;
            best = Mathf.Max(best, hits[i].point.y);   // highest surface below = first one it would hit
        }
        return float.IsNegativeInfinity(best) ? pos.y : best + half + restGap;
    }

    void Update()
    {
        if (landed) return;
        vy -= gravity * Time.deltaTime;
        pos.y += vy * Time.deltaTime;
        if (vy < 0f && pos.y <= restY)
        {
            pos.y = restY;
            landed = true;
            if (highlight)
            {
                highlight.sparkleDelay = new Vector2(0.2f, 0.5f);   // twinkles more often than a placed item
                highlight.blinkEvery = 1.2f;                         // blink-blink every 1.2 s
                transform.position = Snap(pos);
                highlight.enabled = true;                            // Start() records this as its resting spot
            }
        }
        transform.position = Snap(pos);
    }

    Vector3 Snap(Vector3 v)
    {
        if (pixelsPerUnit <= 0f) return v;
        v.x = Mathf.Round(v.x * pixelsPerUnit) / pixelsPerUnit;
        v.y = Mathf.Round(v.y * pixelsPerUnit) / pixelsPerUnit;
        return v;
    }
}
