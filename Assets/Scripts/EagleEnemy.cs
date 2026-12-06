using UnityEngine;

/// Eagle: flies left and right around where it was placed, bobbing gently up and down.
/// Uses a kinematic body, so it ignores gravity but still blocks and hurts Foxy.
public class EagleEnemy : EnemyBase
{
    protected override int DefaultDamage => 25;

    public float speed = 2.5f;
    public float bobHeight = 0.35f;
    public float bobSpeed = 2.5f;

    float originY;
    float phase;

    protected override void Awake()
    {
        base.Awake();
        rb.bodyType = RigidbodyType2D.Kinematic;
        originY = transform.position.y;
        phase = Random.value * Mathf.PI * 2f;
    }

    public override void MoveHome(Vector3 position)
    {
        base.MoveHome(position);
        originY = position.y;   // bob around the new height
    }

    void FixedUpdate()
    {
        if (IsDead) return;
        Vector2 p = rb.position;
        if (AtPatrolLimit(p.x)) TurnAround();
        p.x += dir * speed * Time.fixedDeltaTime;
        p.y = originY + Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight;
        rb.MovePosition(p);
    }
}
