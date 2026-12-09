using UnityEngine;

/// Frog: sits (idle animation), then hops a short distance. Hops back and forth inside its
/// patrol range and turns around instead of hopping into walls or off ledges.
/// Animator parameters: Grounded, VelY.
public class FrogEnemy : EnemyBase
{
    protected override int DefaultDamage => 20;

    public Vector2 idleTimeRange = new Vector2(1.2f, 2.2f);
    public float hopSpeedX = 2.4f;
    public float hopSpeedY = 7.5f;
    public float hopDistance = 1.3f;   // roughly how far one hop travels (used for the boundary check)

    float idleTimer;
    bool hopping;
    float airTime;

    static readonly int GroundedId = Animator.StringToHash("Grounded");
    static readonly int VelYId = Animator.StringToHash("VelY");

    protected override void Awake()
    {
        base.Awake();
        idleTimer = Random.Range(idleTimeRange.x, idleTimeRange.y);
    }

    void FixedUpdate()
    {
        if (IsDead) return;
        bool grounded = IsGrounded();

        if (hopping)
        {
            airTime += Time.fixedDeltaTime;
            if (grounded && airTime > 0.1f && rb.linearVelocity.y <= 0.01f)
            {
                hopping = false;
                idleTimer = Random.Range(idleTimeRange.x, idleTimeRange.y);
            }
            else if (WallAhead(0.05f))
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            }
        }
        else if (grounded)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            idleTimer -= Time.fixedDeltaTime;
            if (idleTimer <= 0f) Hop();
        }

        if (anim)
        {
            anim.SetBool(GroundedId, grounded && !hopping);
            anim.SetFloat(VelYId, rb.linearVelocity.y);
        }
    }

    void Hop()
    {
        float x = transform.position.x;
        bool outside = (dir > 0 && x + hopDistance > MaxX) || (dir < 0 && x - hopDistance < MinX);
        if (outside || WallAhead(hopDistance) || LedgeAhead(hopDistance * 0.6f, 1.5f))
            TurnAround();

        // Still blocked the other way too? Just hop in place.
        float vx = (WallAhead(hopDistance) || LedgeAhead(hopDistance * 0.6f, 1.5f)) ? 0f : dir * hopSpeedX;
        rb.linearVelocity = new Vector2(vx, hopSpeedY);
        hopping = true;
        airTime = 0f;
    }
}
