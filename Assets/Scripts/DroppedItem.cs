using System.Collections.Generic;
using UnityEngine;

/// Added at runtime to an item an enemy drops (ItemCarrier). The item pops up, falls onto the
/// ground or platform below and then stays there, bobbing, twinkling and blinking until it is picked up.
/// If there is nothing below (an eagle defeated over a pit) it arcs sideways onto the nearest ledge instead, so
/// it is never left floating over the pit, out of reach; only with no ground at all nearby does it stay floating
/// where it popped out, so the item can never be lost.
public class DroppedItem : MonoBehaviour
{
    public float popHeight = 1.5f;
    public float gravity = 30f;
    [Tooltip("Gap between the bottom of the item and the ground it lands on.")]
    public float restGap = 0.3f;
    public float pixelsPerUnit = 16f;

    [Tooltip("The item can't be picked up before it has landed and this many seconds have passed, so it is " +
             "always seen popping out (it appears right where Foxy defeated the enemy).")]
    public float minShowTime = 0.5f;

    [Tooltip("Over a pit: how far to each side to look for a ledge to land on.")]
    public float ledgeSearch = 10f;
    [Tooltip("Over a pit: how far onto the ledge (past its edge) the item lands.")]
    public float ledgeInset = 0.75f;

    PickupHighlight highlight;
    Collectible collectible;
    float shownAt;
    Vector3 pos;
    float vy, vx, restY;
    bool landed;

    static readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(16);

    void Awake()
    {
        highlight = GetComponent<PickupHighlight>();
        if (highlight) highlight.enabled = false;   // it starts bobbing once it has landed
        collectible = GetComponent<Collectible>();
        if (collectible) collectible.canTake = false;
        shownAt = Time.time;

        pos = transform.position;
        vy = Mathf.Sqrt(2f * gravity * popHeight);
        if (!FindRest(pos.x, out restY))
        {
            restY = pos.y;   // nothing anywhere near: float where it popped out
            if (FindLedge(out float x, out float y))
            {
                restY = y;
                // Sideways speed that brings it over the ledge exactly when it comes down onto it.
                float drop = pos.y - restY;
                float flight = (vy + Mathf.Sqrt(Mathf.Max(0f, vy * vy + 2f * gravity * drop))) / gravity;
                vx = (x - pos.x) / Mathf.Max(0.1f, flight);
            }
        }
    }

    /// The nearest spot beside a pit with ground under it: steps outwards on both sides, then moves ledgeInset
    /// further on, so the item rests on the ledge, not on its very edge.
    bool FindLedge(out float x, out float y)
    {
        x = y = 0f;
        const float step = 0.25f;
        for (float d = step; d <= ledgeSearch; d += step)
            foreach (int side in new[] { -1, 1 })
            {
                float edge = pos.x + side * d;
                if (!FindRest(edge, out _)) continue;
                x = edge + side * ledgeInset;
                if (!FindRest(x, out y)) { x = edge; FindRest(x, out y); }
                return true;
            }
        return false;
    }

    /// Where the item rests if it falls straight down at x: the first solid surface under its pop-out height.
    bool FindRest(float x, out float rest)
    {
        rest = 0f;
        var sr = GetComponent<SpriteRenderer>();
        float half = sr && sr.sprite ? sr.sprite.bounds.extents.y : 0.6f;
        var filter = new ContactFilter2D { useTriggers = false };
        int n = Physics2D.Raycast(new Vector2(x, pos.y), Vector2.down, filter, hits, 40f);
        float best = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            var c = hits[i].collider;
            if (c.GetComponentInParent<EnemyBase>() || c.GetComponentInParent<FoxyController>()) continue;
            // Started inside a wall beside the pit (a ledge higher than the item): not a place to land.
            if (hits[i].distance <= 0f && x != pos.x) return false;
            best = Mathf.Max(best, hits[i].point.y);   // highest surface below = first one it would hit
        }
        if (float.IsNegativeInfinity(best)) return false;
        rest = best + half + restGap;
        return true;
    }

    void Update()
    {
        if (landed)
        {
            if (collectible && !collectible.canTake && Time.time - shownAt >= minShowTime) collectible.canTake = true;
            return;
        }
        vy -= gravity * Time.deltaTime;
        pos.y += vy * Time.deltaTime;
        pos.x += vx * Time.deltaTime;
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
