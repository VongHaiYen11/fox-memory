using UnityEngine;

/// Eagle: flies left and right around where it was placed, bobbing gently up and down.
/// Uses a kinematic body, so it ignores gravity but still blocks and hurts Foxy.
public class EagleEnemy : EnemyBase
{
    protected override int DefaultDamage => 25;

    public float speed = 2.5f;
    public float bobHeight = 0.35f;
    public float bobSpeed = 2.5f;

    [Header("Dive at Foxy (used by the chapter-1 gatekeeper)")]
    [Tooltip("Swoop at Foxy when they come inside spotting range.")]
    public bool diveAtPlayer;
    [Tooltip("Flying at Foxy never takes blood; it only shoves them back.")]
    public bool shoveOnly;
    [Tooltip("Let Foxy walk past (the gate is open).")]
    public bool gateOpen;

    public float spotRange = 5f;
    public float windupTime = 0.55f;
    public float diveDepth = 2.75f;
    [Tooltip("How far above its patrol height the eagle will chase a jumping Foxy.")]
    public float diveHeight = 4.5f;
    public float diveSpeed = 11f;
    public float returnSpeed = 5f;
    public float cooldown = 1.5f;
    [Tooltip("A shove-only gatekeeper also stops Foxy the moment they cross its line, even by jumping over it.")]
    public bool guardLine = true;
    public float guardLineSlack = 0.2f;

    const float ShoveCooldown = 0.4f;

    enum Flight { Patrol, Windup, Dive, Return }

    float originY;
    float phase;
    float timer;
    float shoveTimer;
    Flight flight;
    Vector2 diveTarget;
    Vector2 returnTarget;
    FoxyController player;
    Collider2D playerCollider;
    Color patrolColor;
    bool flyingAway;
    float exitX;

    public override bool HarmsPlayer => !shoveOnly;
    public override bool CanBeDefeated => !shoveOnly;
    public bool GateOpen => gateOpen;

    protected override void Awake()
    {
        base.Awake();
        rb.bodyType = RigidbodyType2D.Kinematic;
        originY = transform.position.y;
        phase = Random.value * Mathf.PI * 2f;
        if (sr != null) patrolColor = sr.color;
    }

    void Start()
    {
        if (!diveAtPlayer) return;
        player = FindAnyObjectByType<FoxyController>();
        if (player != null) playerCollider = player.GetComponent<Collider2D>();
    }

    /// Chapter 1: with every puzzle piece collected, the eagle lets Foxy through.
    public void OpenGate()
    {
        if (gateOpen) return;
        gateOpen = true;
        flight = Flight.Patrol;
        diveAtPlayer = false;
        if (sr != null) sr.color = patrolColor;
    }

    /// Opens the gate and flies off the right side of the level (no longer blocks or hits Foxy).
    public void FlyAway(float rightEdgeX)
    {
        OpenGate();
        flyingAway = true;
        exitX = rightEdgeX;
        if (col != null) col.enabled = false;
        var gate = GetComponent<EagleGate>();
        if (gate != null) gate.RemoveFence();
        if (sr != null) sr.sortingOrder = 40;
    }

    public override void MoveHome(Vector3 position)
    {
        base.MoveHome(position);
        originY = position.y;   // bob around the new height
    }

    void FixedUpdate()
    {
        if (IsDead) return;

        if (flyingAway)
        {
            Vector3 exit = transform.position;
            exit.x += speed * 4f * Time.fixedDeltaTime;
            exit.y += 1.6f * Time.fixedDeltaTime;
            transform.position = exit;
            if (exit.x > exitX) Destroy(gameObject);
            return;
        }

        Vector2 p = rb.position;
        shoveTimer -= Time.fixedDeltaTime;
        if (guardLine && shoveOnly && !gateOpen && player != null && !player.IsDead &&
            player.transform.position.x > p.x + guardLineSlack)
        {
            // Foxy reached the line: dive at them and push them back (even if they jumped over the collider).
            diveTarget = new Vector2(p.x - 0.4f, Mathf.Clamp(player.transform.position.y, p.y - diveDepth, p.y + diveHeight));
            flight = Flight.Windup;
            timer = 0f;
            Shove(player, 10.5f, 5f);
        }
        if (diveAtPlayer && sr != null && UpdateDive(p)) return;

        if (AtPatrolLimit(p.x)) TurnAround();
        p.x += dir * speed * Time.fixedDeltaTime;
        p.y = originY + Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight;
        rb.MovePosition(p);
    }

    bool UpdateDive(Vector2 position)
    {
        timer -= Time.fixedDeltaTime;
        switch (flight)
        {
            case Flight.Patrol:
                if (gateOpen || timer > 0f || !TryGetDiveTarget(out diveTarget)) return false;
                returnTarget = new Vector2(position.x, originY);
                FaceTarget(diveTarget.x);
                flight = Flight.Windup;
                timer = windupTime;
                return true;

            case Flight.Windup:
                if (gateOpen || player == null || player.IsDead)
                {
                    flight = Flight.Return;
                    sr.color = patrolColor;
                }
                else if (timer <= 0f)
                {
                    flight = Flight.Dive;
                    sr.color = patrolColor;
                }
                else
                {
                    float pulse = Mathf.PingPong((windupTime - timer) * 6f, 1f);
                    sr.color = Color.Lerp(patrolColor, new Color32(255, 125, 90, 255), 0.55f + pulse * 0.45f);
                }
                return true;

            case Flight.Dive:
                if (MoveToward(position, diveTarget, diveSpeed)) flight = Flight.Return;
                return true;

            case Flight.Return:
                FaceTarget(returnTarget.x);
                if (MoveToward(position, returnTarget, returnSpeed))
                {
                    flight = Flight.Patrol;
                    timer = cooldown;
                }
                return true;

            default:
                return false;
        }
    }

    bool TryGetDiveTarget(out Vector2 target)
    {
        target = default;
        if (player == null || player.IsDead || playerCollider == null) return false;

        Vector2 playerCenter = playerCollider.bounds.center;
        if (Mathf.Abs(playerCenter.x - originX) > spotRange ||
            playerCenter.y > originY + diveHeight || playerCenter.y < originY - diveDepth - 0.5f)
            return false;

        float colliderHeight = col.bounds.center.y - transform.position.y;
        target = new Vector2(
            Mathf.Clamp(playerCenter.x, MinX, MaxX),
            Mathf.Clamp(playerCenter.y - colliderHeight, originY - diveDepth, originY + diveHeight));
        return true;
    }

    void FaceTarget(float targetX)
    {
        float delta = targetX - rb.position.x;
        if (Mathf.Abs(delta) > 0.01f) Face(delta > 0f ? 1 : -1);
    }

    bool MoveToward(Vector2 position, Vector2 target, float travelSpeed)
    {
        Vector2 next = Vector2.MoveTowards(position, target, travelSpeed * Time.fixedDeltaTime);
        rb.MovePosition(next);
        return next == target;
    }

    void OnCollisionEnter2D(Collision2D c) => Shove(c);
    void OnCollisionStay2D(Collision2D c) => Shove(c);

    /// Shove-only gatekeeper: touching Foxy pushes them back (no blood, no hurt stun).
    void Shove(Collision2D c)
    {
        if (!shoveOnly || gateOpen) return;
        var foxy = c.collider.GetComponentInParent<FoxyController>();
        if (foxy == null) return;

        // Only when Foxy is on the trail side of the eagle; once they are past, the eagle is company.
        if (foxy.transform.position.x > transform.position.x + 0.15f) return;

        bool diving = flight == Flight.Dive || flight == Flight.Windup;
        Shove(foxy, diving ? 9f : 6f, diving ? 5.5f : 3.5f);
    }

    void Shove(FoxyController foxy, float knockbackX, float knockbackY)
    {
        if (shoveTimer > 0f) return;
        shoveTimer = ShoveCooldown;
        foxy.Shove(-1f, knockbackX, knockbackY);
    }
}
