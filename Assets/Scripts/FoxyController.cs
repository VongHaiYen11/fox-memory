using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// Foxy: run, jump (variable height, coyote time, jump buffer), crouch, look up,
/// stomp enemies, take damage with knockback, die/respawn by reloading the level.
/// Animator parameters: Speed, VelY, Grounded, Crouch, LookUp, Hurt.
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D), typeof(Animator))]
public class FoxyController : MonoBehaviour
{
    [Header("Input (Player map: Move, Jump, Crouch)")]
    public InputActionAsset actions;

    [Header("Movement")]
    public float runSpeed = 7f;
    public float groundAcceleration = 70f;
    [Tooltip("Run at the same forward speed on slopes as on flat ground (off = slopes slow Foxy down).")]
    public bool keepSpeedOnSlopes = true;
    public float airAcceleration = 40f;
    public float jumpHeight = 3.6f;
    [Tooltip("Share of upward speed kept when Jump is released early (lower = shorter taps).")]
    [Range(0f, 1f)] public float jumpReleaseKeep = 0.6f;
    [Tooltip("A tap always rises at least this long before the jump can be cut short.")]
    public float minJumpHoldTime = 0.12f;
    [Tooltip("Gravity multiplier near the top of the jump while Jump is held (hang time).")]
    [Range(0.1f, 1f)] public float apexGravityMultiplier = 0.5f;
    public float apexSpeedThreshold = 2.5f;
    [Tooltip("Print jump input/jumps to the Console (for troubleshooting).")]
    public bool logJumps = false;
    public float coyoteTime = 0.1f;
    public float jumpBufferTime = 0.12f;
    public float gravityScale = 3f;
    public float maxFallSpeed = 18f;

    [Header("Auto run")]
    [Tooltip("Foxy runs right on their own at Run Speed and can't turn back; Jump still works. " +
             "Switched by the AUTO RUN button / R key (AutoRunToggle).")]
    public bool autoRun = false;

    [Header("Health / combat")]
    public int maxHearts = 3;
    public float stompBounce = 11f;
    public Vector2 knockback = new Vector2(6f, 8f);
    public float hurtStunTime = 0.45f;
    public float invulnerableTime = 1.4f;
    public float fallDeathY = -4f;
    public float respawnDelay = 1.2f;
    [Tooltip("Reload the level Respawn Delay after dying (campaign). Endless Mode turns this off and shows its " +
             "Game Over screen instead (it listens to Died).")]
    public bool reloadOnDeath = true;
    /// Raised once when Foxy dies (last heart lost or fell into a pit).
    public event System.Action Died;

    [Header("Collider (standing / crouching)")]
    public Vector2 standSize = new Vector2(0.8f, 1.3f);
    public Vector2 crouchSize = new Vector2(0.8f, 0.95f);

    [Header("Ladders")]
    public float climbSpeed = 3.5f;

    [Header("Double jump (press Jump again in mid-air)")]
    [Tooltip("How many extra jumps in the air (0 = no double jump).")]
    public int maxAirJumps = 1;
    [Tooltip("Height (tiles) the second jump adds from where Foxy is in the air.")]
    public float airJumpHeight = 3f;
    [Tooltip("Horizontal speed after a double jump, as a multiple of Run Speed (until landing).")]
    public float airJumpSpeedMultiplier = 1.5f;

    public bool IsGrounded => grounded;
    public bool IsClimbing => climbing;
    public bool IsDead => dead;
    public bool IsInvulnerable => invulnerableTimer > 0f;

    Rigidbody2D rb;
    CapsuleCollider2D col;
    Animator anim;
    SpriteRenderer sr;
    InputAction moveAction, jumpAction, crouchAction;

    Vector2 move;
    bool jumpHeld, jumpPressed, crouchHeld;
    bool jumpButtonPressed;   // the Jump button itself (Space / gamepad), not Up - used to jump off ladders
    bool grounded, jumping, crouching, dead;

    // Ladders
    Ladder ladder;            // ladder Foxy is currently overlapping
    bool climbing;
    Collider2D ignoredPlatform;   // ladder-top floor Foxy is passing through
    bool hasClimbParam, hasAirJumpParam;
    int airJumpsLeft;
    bool airBoost;            // moving faster after a double jump, until landing
    bool fullJump;            // double jump: always full height (not cut short by releasing Jump)
    Vector2 groundNormal = Vector2.up;
    float coyoteTimer, jumpBufferTimer, hurtTimer, invulnerableTimer, jumpTime;
    Vector2 velocityBeforePhysics;
    int facing = 1;

    // Scripted input (used by the automated play-mode smoke test)
    bool scripted;
    Vector2 scriptedMove;
    bool scriptedJump, scriptedJumpPrev;

    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(8);
    ContactFilter2D solidFilter;

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int VelYId = Animator.StringToHash("VelY");
    static readonly int GroundedId = Animator.StringToHash("Grounded");
    static readonly int CrouchId = Animator.StringToHash("Crouch");
    static readonly int LookUpId = Animator.StringToHash("LookUp");
    static readonly int HurtId = Animator.StringToHash("Hurt");
    static readonly int ClimbId = Animator.StringToHash("Climb");
    static readonly int AirJumpId = Animator.StringToHash("AirJump");
    static readonly int JumpStateId = Animator.StringToHash("Jump");

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<CapsuleCollider2D>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        rb.gravityScale = gravityScale;
        rb.freezeRotation = true;
        col.sharedMaterial = new PhysicsMaterial2D("Foxy (no friction)") { friction = 0f, bounciness = 0f };
        SetColliderSize(standSize);

        solidFilter = new ContactFilter2D { useTriggers = false };

        if (actions != null)
        {
            var map = actions.FindActionMap("Player", false);
            moveAction = map?.FindAction("Move");
            jumpAction = map?.FindAction("Jump");
            crouchAction = map?.FindAction("Crouch");
        }

        foreach (var p in anim.parameters)
        {
            if (p.nameHash == ClimbId) hasClimbParam = true;
            if (p.nameHash == AirJumpId) hasAirJumpParam = true;
        }

        GameSession.Reset(maxHearts);
    }

    void OnEnable() { actions?.FindActionMap("Player", false)?.Enable(); }
    void OnDisable() { actions?.FindActionMap("Player", false)?.Disable(); }

    public void SetScriptedInput(bool enabled, Vector2 moveInput = default, bool jump = false)
    {
        scripted = enabled;
        scriptedMove = moveInput;
        scriptedJump = jump;
    }

    // ------------------------------------------------------------------ input
    void ReadInput()
    {
        bool prevHeld = jumpHeld;
        if (scripted)
        {
            move = scriptedMove;
            jumpHeld = scriptedJump;
            jumpPressed |= scriptedJump && !scriptedJumpPrev;
            jumpButtonPressed |= scriptedJump && !scriptedJumpPrev;
            scriptedJumpPrev = scriptedJump;
            crouchHeld = scriptedMove.y < -0.5f;
            return;
        }

        if (moveAction != null)
        {
            move = moveAction.ReadValue<Vector2>();
            jumpHeld = jumpAction != null && jumpAction.IsPressed();
            jumpPressed |= jumpAction != null && jumpAction.WasPressedThisFrame();
            jumpButtonPressed |= jumpAction != null && jumpAction.WasPressedThisFrame();
            crouchHeld = (crouchAction != null && crouchAction.IsPressed()) || move.y < -0.5f;
        }
        else
        {
            // Fallback if no action asset is assigned
            var kb = Keyboard.current;
            float x = 0f, y = 0f;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) x -= 1f;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) x += 1f;
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) y += 1f;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) y -= 1f;
                jumpHeld = kb.spaceKey.isPressed;
                jumpPressed |= kb.spaceKey.wasPressedThisFrame;
                jumpButtonPressed |= kb.spaceKey.wasPressedThisFrame;
            }
            move = new Vector2(x, y);
            crouchHeld = y < -0.5f;
        }
        // Up / W also jumps (as in most platformers).
        if (move.y > 0.5f) jumpHeld = true;
        if (!prevHeld && jumpHeld) jumpPressed = true;
        if (logJumps && jumpPressed) Debug.Log($"[Foxy] Jump pressed (grounded={grounded}, crouching={crouching}, stunned={hurtTimer > 0f})");
    }

    // ------------------------------------------------------------------ loop
    void Update()
    {
        if (dead) return;

        ReadInput();
        if (jumpPressed) { jumpBufferTimer = jumpBufferTime; jumpPressed = false; }

        // Variable jump height: releasing Jump while rising cuts the jump short
        // (but a quick tap still gets a readable hop).
        if (jumping) jumpTime += Time.deltaTime;
        if (jumping && !fullJump && !jumpHeld && rb.linearVelocity.y > 0f && jumpTime >= minJumpHoldTime)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpReleaseKeep);
            jumping = false;
        }

        if (transform.position.y < fallDeathY) Die();

        // Blink while invulnerable
        if (invulnerableTimer > 0f)
        {
            invulnerableTimer -= Time.deltaTime;
            if (sr) sr.enabled = invulnerableTimer <= 0f || Mathf.Repeat(invulnerableTimer, 0.16f) > 0.06f;
        }
        else if (sr && !sr.enabled) sr.enabled = true;

        UpdateAnimator();
    }

    void FixedUpdate()
    {
        if (dead) return;
        float dt = Time.fixedDeltaTime;

        grounded = CheckGround();
        if (grounded && rb.linearVelocity.y <= 0.01f) jumping = false;
        coyoteTimer = grounded ? coyoteTime : coyoteTimer - dt;
        jumpBufferTimer -= dt;
        hurtTimer -= dt;

        bool stunned = hurtTimer > 0f;

        // ---- ladders
        RestoreIgnoredPlatform();
        if (climbing && (stunned || ladder == null)) EndClimb();
        if (!climbing && !stunned && ladder != null && WantsToClimb()) StartClimb();
        if (climbing)
        {
            bool jumpOff = jumpButtonPressed;
            jumpButtonPressed = false;
            if (jumpOff || Mathf.Abs(move.x) > 0.5f)
            {
                EndClimb();   // step or jump off the ladder
                if (jumpOff) { coyoteTimer = coyoteTime; jumpBufferTimer = jumpBufferTime; }
            }
            else
            {
                ClimbStep();
                return;
            }
        }
        jumpButtonPressed = false;

        float inputX = stunned ? 0f : Mathf.Abs(move.x) > 0.2f ? Mathf.Sign(move.x) : 0f;
        // Auto Run: always forward at full speed; Left/Right (and crouching, which would stop Foxy) are ignored.
        if (autoRun && !stunned) inputX = 1f;

        bool wantCrouch = !stunned && grounded && crouchHeld && !autoRun;
        if (wantCrouch != crouching)
        {
            if (wantCrouch || CanStandUp())
            {
                crouching = wantCrouch;
                SetColliderSize(crouching ? crouchSize : standSize);
            }
        }
        if (crouching) inputX = 0f;
        if (inputX != 0f) facing = (int)inputX;

        if (grounded) { airJumpsLeft = maxAirJumps; airBoost = false; }
        if (stunned) airBoost = false;

        Vector2 v = rb.linearVelocity;
        if (!stunned)
        {
            if (airBoost)
            {
                // After a double jump: faster in the air, and keep the momentum when no key is held.
                if (inputX != 0f) v.x = Mathf.MoveTowards(v.x, inputX * runSpeed * airJumpSpeedMultiplier, airAcceleration * dt);
            }
            else
            {
                float accel = grounded ? groundAcceleration : airAcceleration;
                v.x = Mathf.MoveTowards(v.x, inputX * runSpeed, accel * dt);
            }
        }

        // Jump (buffered + coyote time), or a double jump in mid-air
        if (!stunned && jumpBufferTimer > 0f && !crouching)
        {
            if (coyoteTimer > 0f)
            {
                v.y = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y) * gravityScale * jumpHeight);
                if (logJumps) Debug.Log($"[Foxy] Jump! vy={v.y:F1}");
                StartJump();
                fullJump = false;
            }
            else if (airJumpsLeft > 0)
            {
                airJumpsLeft--;
                v.y = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y) * gravityScale * airJumpHeight);
                if (inputX != 0f)
                {
                    // Left/right held: boost forward and play the roll spin.
                    facing = (int)inputX;
                    v.x = inputX * runSpeed * airJumpSpeedMultiplier;
                    airBoost = true;
                    if (hasAirJumpParam) anim.SetTrigger(AirJumpId);
                }
                else
                {
                    // No direction: just jump higher, straight up, with the normal jump pose.
                    airBoost = false;
                    if (anim.HasState(0, JumpStateId)) anim.Play(JumpStateId, 0, 0f);
                }
                if (logJumps) Debug.Log($"[Foxy] Double jump! vy={v.y:F1} vx={v.x:F1} boost={airBoost}");
                StartJump();
                fullJump = true;
            }
        }

        if (grounded && !jumping && !stunned)
        {
            // Stick to the ground, walk along slopes, and don't slide down them when idle.
            rb.gravityScale = 0f;
            Vector2 along = new Vector2(groundNormal.y, -groundNormal.x);
            // along has length 1, so `along * v.x` keeps the TOTAL speed and Foxy covers less ground on a slope
            // (71% on 45 degrees). Dividing by along.x (> 0.5: ground normals are at most 60 degrees) keeps the
            // forward speed instead: same pace uphill, downhill and on flat ground.
            v = keepSpeedOnSlopes ? along * (v.x / along.x) : along * v.x;
        }
        else
        {
            // Lighter gravity around the apex while Jump is held: a little hang time,
            // so the jump and fall poses are clearly visible.
            bool nearApex = !stunned && jumpHeld && Mathf.Abs(v.y) < apexSpeedThreshold;
            rb.gravityScale = nearApex ? gravityScale * apexGravityMultiplier : gravityScale;
        }

        v.y = Mathf.Max(v.y, -maxFallSpeed);
        rb.linearVelocity = v;
        velocityBeforePhysics = v;
    }

    void StartJump()
    {
        jumping = true;
        jumpTime = 0f;
        grounded = false;
        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
    }

    // ------------------------------------------------------------------ ladders
    bool WantsToClimb()
    {
        float feet = rb.position.y;
        if (move.y > 0.5f) return feet < ladder.TopY - 0.1f;           // Up below the top: climb up (instead of jumping)
        if (move.y < -0.5f) return feet > ladder.BottomY + 0.3f;       // Down at the top: climb down
        return false;
    }

    void StartClimb()
    {
        climbing = true;
        jumping = false;
        airJumpsLeft = maxAirJumps;   // grabbing a ladder recharges the double jump
        airBoost = false;
        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
        if (crouching) { crouching = false; SetColliderSize(standSize); }
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        rb.position = new Vector2(ladder.CenterX, rb.position.y);
        if (ladder.topPlatform)
        {
            Physics2D.IgnoreCollision(col, ladder.topPlatform, true);   // pass through the floor at the top
            ignoredPlatform = ladder.topPlatform;
        }
    }

    void ClimbStep()
    {
        rb.gravityScale = 0f;
        jumpBufferTimer = 0f;   // Up presses while climbing don't queue a jump
        float dir = Mathf.Abs(move.y) > 0.3f ? Mathf.Sign(move.y) : 0f;
        float feet = rb.position.y;

        if (dir > 0f && feet >= ladder.TopY - 0.05f)
        {
            // Climbed off the top: stand on the floor above.
            rb.position = new Vector2(rb.position.x, ladder.TopY + 0.02f);
            rb.linearVelocity = Vector2.zero;
            EndClimb();
            return;
        }
        if (dir < 0f && grounded && feet <= ladder.BottomY + 0.5f)
        {
            EndClimb();   // reached the ground at the bottom
            return;
        }

        rb.linearVelocity = new Vector2(0f, dir * climbSpeed);
        velocityBeforePhysics = rb.linearVelocity;
    }

    void EndClimb()
    {
        if (!climbing) return;
        climbing = false;
        rb.gravityScale = gravityScale;
        anim.speed = 1f;
    }

    // Collide with the ladder-top floor again once Foxy is no longer inside it.
    void RestoreIgnoredPlatform()
    {
        if (climbing || ignoredPlatform == null) return;
        if (col.enabled && col.Distance(ignoredPlatform).isOverlapped) return;
        Physics2D.IgnoreCollision(col, ignoredPlatform, false);
        ignoredPlatform = null;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        var l = other.GetComponent<Ladder>();
        if (l) ladder = l;
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (ladder == null) { var l = other.GetComponent<Ladder>(); if (l) ladder = l; }
    }

    void OnTriggerExit2D(Collider2D other)
    {
        var l = other.GetComponent<Ladder>();
        if (l && l == ladder) ladder = null;
    }

    bool CheckGround()
    {
        if (rb.linearVelocity.y > 0.1f && jumping) return false;
        int n = col.Cast(Vector2.down, solidFilter, hits, 0.08f);
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (h.collider.isTrigger || h.normal.y < 0.5f) continue;
            groundNormal = h.normal;
            return true;
        }
        groundNormal = Vector2.up;
        return false;
    }

    bool CanStandUp()
    {
        float extra = standSize.y - crouchSize.y;
        int n = col.Cast(Vector2.up, solidFilter, hits, extra);
        for (int i = 0; i < n; i++)
            if (!hits[i].collider.isTrigger && hits[i].collider.GetComponent<PlatformEffector2D>() == null) return false;
        return true;
    }

    void SetColliderSize(Vector2 size)
    {
        col.direction = CapsuleDirection2D.Vertical;
        col.size = size;
        col.offset = new Vector2(0f, size.y * 0.5f);
    }

    void UpdateAnimator()
    {
        if (sr) sr.flipX = facing < 0;
        anim.SetFloat(SpeedId, grounded ? Mathf.Abs(rb.linearVelocity.x) : 0f);
        anim.SetFloat(VelYId, rb.linearVelocity.y);
        anim.SetBool(GroundedId, grounded);
        anim.SetBool(CrouchId, crouching);
        anim.SetBool(LookUpId, false);   // Up arrow is Jump, so the look-up pose is not used
        anim.SetBool(HurtId, hurtTimer > 0f || dead);
        if (hasClimbParam) anim.SetBool(ClimbId, climbing);
        // Climb animation only plays while actually moving on the ladder.
        anim.speed = climbing && Mathf.Abs(rb.linearVelocity.y) < 0.05f ? 0f : 1f;
    }

    // ------------------------------------------------------------------ combat
    void OnCollisionEnter2D(Collision2D c) => HandleEnemyContact(c);
    void OnCollisionStay2D(Collision2D c) => HandleEnemyContact(c);

    void HandleEnemyContact(Collision2D c)
    {
        if (dead) return;
        var enemy = c.collider.GetComponentInParent<EnemyBase>();
        if (enemy == null || enemy.IsDead) return;

        float feet = col.bounds.min.y;
        float enemyTop = c.collider.bounds.max.y;
        bool fromAbove = feet >= enemyTop - 0.3f && velocityBeforePhysics.y <= 0.5f;
        if (fromAbove)
        {
            enemy.Stomp();
            jumping = jumpHeld;   // holding Jump gives a higher bounce
            rb.gravityScale = gravityScale;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, stompBounce);
            velocityBeforePhysics = rb.linearVelocity;
        }
        else
        {
            float side = Mathf.Sign(transform.position.x - enemy.transform.position.x);
            TakeDamage(side == 0 ? -facing : side);
        }
    }

    /// side: +1 knocks Foxy to the right, -1 to the left.
    public void TakeDamage(float side)
    {
        if (dead || invulnerableTimer > 0f) return;
        EndClimb();
        GameSession.SetHearts(GameSession.Hearts - 1);
        if (GameSession.Hearts <= 0) { Die(); return; }

        hurtTimer = hurtStunTime;
        invulnerableTimer = invulnerableTime;
        jumping = false;
        crouching = false;
        SetColliderSize(standSize);
        rb.gravityScale = gravityScale;
        rb.linearVelocity = new Vector2(side * knockback.x, knockback.y);
        velocityBeforePhysics = rb.linearVelocity;
        facing = side > 0 ? -1 : 1;   // face the thing that hit us
    }

    public void Die()
    {
        if (dead) return;
        EndClimb();
        dead = true;
        GameSession.SetHearts(0);
        if (sr) sr.enabled = true;
        anim.SetBool(HurtId, true);
        anim.SetFloat(SpeedId, 0f);
        rb.gravityScale = gravityScale;
        rb.linearVelocity = new Vector2(0f, transform.position.y < fallDeathY ? 0f : 9f);
        col.enabled = false;   // fall out of the level
        Died?.Invoke();
        if (reloadOnDeath) Invoke(nameof(Respawn), respawnDelay);
    }

    void Respawn() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
}
