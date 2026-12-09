using UnityEngine;

/// A climbable area. Put it on an (empty) GameObject with a trigger BoxCollider2D covering the ladder.
/// Optional topPlatform: the floor at the top of the ladder; Foxy passes through it while climbing.
public class Ladder : MonoBehaviour
{
    public Collider2D topPlatform;

    Collider2D area;

    void Awake()
    {
        area = GetComponent<Collider2D>();
        if (area) area.isTrigger = true;
    }

    public float CenterX => area.bounds.center.x;
    public float BottomY => area.bounds.min.y;
    /// Where Foxy's feet end up when climbing off the top.
    public float TopY => topPlatform ? topPlatform.bounds.max.y : area.bounds.max.y;

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        var c = GetComponent<Collider2D>();
        if (!c) return;
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }
#endif
}
