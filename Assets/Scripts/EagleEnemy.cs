using UnityEngine;

[DefaultExecutionOrder(100)]
public class EagleEnemy : EnemyBase
{
    protected override int DefaultDamage => 25;

    public float speed = 2.5f;
    public float bobHeight = 0.35f;
    public float bobSpeed = 2.5f;

    const float DiveSpeed = 26f;
    const float ReturnSpeed = 12f;
    const float ExitSpeed = 16f;

    enum Flight { Patrol, Dive, Return, Exit }

    float originY;
    float phase;
    Flight flight;
    EagleGate gate;
    FoxyController player;
    Rigidbody2D playerBody;
    Collider2D playerCollider;
    float guardX;
    float interceptBeforeX;
    float exitX;

    public override bool HarmsPlayer => gate == null;
    public override bool CanBeDefeated => gate == null;
    public bool GateOpen => flight == Flight.Exit;

    protected override void Awake()
    {
        base.Awake();
        rb.bodyType = RigidbodyType2D.Kinematic;
        originY = transform.position.y;
        phase = Random.value * Mathf.PI * 2f;
    }

    internal void Guard(EagleGate owner, FoxyController target, float zoneStart, float interceptBefore)
    {
        gate = owner;
        player = target;
        playerBody = target.GetComponent<Rigidbody2D>();
        playerCollider = target.GetComponent<Collider2D>();
        guardX = zoneStart;
        interceptBeforeX = interceptBefore;
        col.isTrigger = true;
    }

    internal void FlyAway(float rightEdgeX)
    {
        flight = Flight.Exit;
        exitX = rightEdgeX;
        col.enabled = false;
        Face(1);
        if (sr != null) sr.sortingOrder = 40;
    }

    public override void MoveHome(Vector3 position)
    {
        base.MoveHome(position);
        originY = position.y;
    }

    void FixedUpdate()
    {
        if (IsDead) return;
        float step = Time.fixedDeltaTime;
        Vector2 position = rb.position;

        if (flight == Flight.Exit)
        {
            rb.MovePosition(position + new Vector2(ExitSpeed, 2.5f) * step);
            if (position.x >= exitX) Destroy(gameObject);
            return;
        }

        if (gate != null && UpdateGuard(position, step)) return;

        if (AtPatrolLimit(position.x)) TurnAround();
        position.x += dir * speed * step;
        position.y = originY + Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight;
        rb.MovePosition(position);
    }

    bool UpdateGuard(Vector2 position, float step)
    {
        bool canDive = player != null && !player.IsDead && !player.IsFrozen &&
            !player.IsBeingShovedByEagle && !gate.HasEnoughPieces;
        if (canDive && playerBody.position.x >= guardX) flight = Flight.Dive;

        if (flight == Flight.Dive)
        {
            if (!canDive || playerBody.position.x < guardX - 0.5f)
            {
                flight = Flight.Return;
            }
            else
            {
                if (col.Distance(playerCollider).isOverlapped && TryHitPlayer()) return true;

                Vector2 target = playerBody.position + (Vector2)(playerCollider.bounds.center - playerCollider.transform.position);
                target -= (Vector2)(col.bounds.center - col.transform.position);
                Vector2 velocity = playerBody.linearVelocity;
                float maxRunSpeed = player.runSpeed * player.boostSpeedMultiplier * player.airJumpSpeedMultiplier;
                float timeBudget = Mathf.Max(3f * step, (interceptBeforeX - playerBody.position.x) / maxRunSpeed);
                float travelSpeed = Mathf.Max(DiveSpeed, (Vector2.Distance(position, target) + 0.5f) / timeBudget);
                float lead = Mathf.Min(Vector2.Distance(position, target) / travelSpeed, timeBudget);
                Vector2 intercept = target + velocity * lead + Physics2D.gravity * (0.5f * playerBody.gravityScale * lead * lead);
                Vector2 aim = Vector2.MoveTowards(position, intercept, travelSpeed * step);
                FaceTarget(position, aim);
                rb.MovePosition(aim);
                return true;
            }
        }

        if (flight != Flight.Return) return false;
        Vector2 home = new Vector2(originX, originY);
        FaceTarget(position, home);
        Vector2 next = Vector2.MoveTowards(position, home, ReturnSpeed * step);
        rb.MovePosition(next);
        if (next == home) flight = Flight.Patrol;
        return true;
    }

    void FaceTarget(Vector2 position, Vector2 target)
    {
        float delta = target.x - position.x;
        if (Mathf.Abs(delta) > 0.01f) Face(delta > 0f ? 1 : -1);
    }

    void OnTriggerEnter2D(Collider2D other) => CheckContact(other);
    void OnTriggerStay2D(Collider2D other) => CheckContact(other);

    void CheckContact(Collider2D other)
    {
        if (flight == Flight.Dive && other == playerCollider) TryHitPlayer();
    }

    bool TryHitPlayer()
    {
        if (!gate.TryShove(player)) return false;
        flight = Flight.Return;
        return true;
    }
}
