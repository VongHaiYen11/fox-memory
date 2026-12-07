using System.Collections.Generic;
using UnityEngine;

/// Shared enemy behaviour: patrol bounds around the starting position, facing, ground/wall/ledge
/// checks, and being stomped (death puff, then removed). Touching an enemy from the side hurts
/// Foxy; that is handled in FoxyController.
[RequireComponent(typeof(Rigidbody2D))]
public abstract class EnemyBase : MonoBehaviour
{
    [Tooltip("True when the sprite art looks to the left with flipX off (opossum, frog, eagle).")]
    public bool artFacesLeft = true;
    [Tooltip("How far (world units) the enemy may move left/right of where it was placed.")]
    public float patrolRange = 3f;
    public Sprite[] deathFx;
    public float deathFxFps = 14f;
    [Tooltip("Blood Foxy loses when this enemy hits them (out of 100). 0 = this enemy type's default " +
             "(opossum 15, frog 20, eagle 25).")]
    [SerializeField] int damageOverride;

    /// Blood this enemy takes from Foxy per hit.
    public int Damage => damageOverride > 0 ? damageOverride : DefaultDamage;

    /// False for gatekeepers (the chapter-1 eagle): touching them never takes blood; they push Foxy instead.
    public virtual bool HarmsPlayer => true;

    /// False for gatekeepers: stomping or the sword cannot defeat them.
    public virtual bool CanBeDefeated => true;
    protected virtual int DefaultDamage => 20;

    public bool IsDead { get; private set; }
    /// Raised when the enemy is defeated, just before it is removed (e.g. ItemCarrier drops its item).
    public event System.Action<EnemyBase> Died;
    public float MinX => originX - patrolRange;
    public float MaxX => originX + patrolRange;
    public int Direction => dir;

    /// Moves the enemy and makes that its new patrol centre (used by the test scenes).
    public virtual void MoveHome(Vector3 position)
    {
        transform.position = position;
        if (rb) rb.position = position;
        originX = position.x;
    }

    protected Rigidbody2D rb;
    protected Collider2D col;
    protected SpriteRenderer sr;
    protected Animator anim;
    protected float originX;
    protected int dir = -1;

    static readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(8);
    static ContactFilter2D solidFilter = new ContactFilter2D { useTriggers = false };

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
        originX = transform.position.x;
        rb.freezeRotation = true;
        col.sharedMaterial = new PhysicsMaterial2D(name + " (no friction)") { friction = 0f, bounciness = 0f };

        // Start out walking the way the sprite was facing when it was placed in the scene.
        bool facingRight = sr != null && (sr.flipX == artFacesLeft);
        Face(facingRight ? 1 : -1);
    }

    protected void Face(int d)
    {
        dir = d >= 0 ? 1 : -1;
        if (sr) sr.flipX = artFacesLeft ? dir > 0 : dir < 0;
    }

    protected void TurnAround() => Face(-dir);

    /// True when the enemy has reached the edge of its patrol area in the direction it is moving.
    protected bool AtPatrolLimit(float x) => (dir > 0 && x >= MaxX) || (dir < 0 && x <= MinX);

    public virtual void Stomp()
    {
        if (IsDead || !CanBeDefeated) return;
        IsDead = true;
        GameAudio.Play(Sfx.Explosion);
        Died?.Invoke(this);
        SpriteFx.Spawn(deathFx, col.bounds.center, deathFxFps, sr ? sr.sortingOrder + 1 : 30);
        Destroy(gameObject);
    }

    // ------------------------------------------------------------------ environment queries
    protected bool IsGrounded()
    {
        int n = col.Cast(Vector2.down, solidFilter, hits, 0.08f);
        for (int i = 0; i < n; i++)
            if (IsSolid(hits[i].collider, false) && hits[i].normal.y > 0.5f) return true;
        return false;
    }

    /// A wall (or another enemy) directly ahead.
    protected bool WallAhead(float distance = 0.12f)
    {
        int n = col.Cast(new Vector2(dir, 0f), solidFilter, hits, distance);
        for (int i = 0; i < n; i++)
            if (IsSolid(hits[i].collider, true) && Mathf.Abs(hits[i].normal.x) > 0.7f) return true;
        return false;
    }

    /// No ground under the point `ahead` units in front of the collider's leading edge.
    protected bool LedgeAhead(float ahead = 0.15f, float depth = 1.2f)
    {
        var b = col.bounds;
        var origin = new Vector2(b.center.x + dir * (b.extents.x + ahead), b.min.y + 0.4f);
        int n = Physics2D.Raycast(origin, Vector2.down, solidFilter, hits, 0.4f + depth);
        for (int i = 0; i < n; i++)
            if (IsSolid(hits[i].collider, false)) return false;
        return true;
    }

    bool IsSolid(Collider2D c, bool enemiesCount)
    {
        if (c == null || c == col || c.isTrigger) return false;
        if (c.GetComponentInParent<FoxyController>() != null) return false;
        if (c.GetComponentInParent<EnemyBase>() != null) return enemiesCount;
        return true;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        float o = Application.isPlaying ? originX : transform.position.x;
        float y = transform.position.y + 0.1f;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(new Vector3(o - patrolRange, y), new Vector3(o + patrolRange, y));
        Gizmos.DrawLine(new Vector3(o - patrolRange, y - 0.3f), new Vector3(o - patrolRange, y + 0.3f));
        Gizmos.DrawLine(new Vector3(o + patrolRange, y - 0.3f), new Vector3(o + patrolRange, y + 0.3f));
    }
#endif
}
