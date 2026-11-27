using UnityEngine;

/// Ground walker (opossum): runs back and forth inside its patrol range,
/// turning early at walls, other enemies and ledges.
public class WalkerEnemy : EnemyBase
{
    public float speed = 2.2f;

    void FixedUpdate()
    {
        if (IsDead) return;
        bool grounded = IsGrounded();
        if (grounded && (AtPatrolLimit(transform.position.x) || WallAhead() || LedgeAhead()))
            TurnAround();

        rb.linearVelocity = new Vector2(grounded ? dir * speed : 0f, rb.linearVelocity.y);
    }
}
