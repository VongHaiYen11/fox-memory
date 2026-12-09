using System.Collections;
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
    [Header("Input (Player map: Move, Jump, Crouch, Sprint)")]
    public InputActionAsset actions;

    [Header("Movement")]
    public float runSpeed = 7f;
    public float groundAcceleration = 70f;
    [Tooltip("Run at the same forward speed on slopes as on flat ground (off = slopes slow Foxy down).")]
    public bool keepSpeedOnSlopes;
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

    [Header("Power boost (hold Sprint / Shift; uses the cherry power bar)")]
    [Tooltip("Run speed multiplier while boosting.")]
    public float boostSpeedMultiplier = 1.4f;
    [Tooltip("Jump height multiplier for a jump (or double jump) started while boosting.")]
    public float boostJumpMultiplier = 1.3f;
    [Tooltip("Power used per second while running with the boost (out of 100).")]
    public float boostDrainPerSecond = 20f;
    [Tooltip("Power used by one boosted jump (out of 100).")]
    public float boostJumpCost = 10f;

    [Header("Health / combat")]
    [Tooltip("Full blood bar. Each enemy / spike takes its own amount (EnemyBase / Hazard damage).")]
    public int maxBlood = 100;
    public float stompBounce = 11f;
    public Vector2 knockback = new Vector2(6f, 8f);
    public float hurtStunTime = 0.45f;
    public float invulnerableTime = 1.4f;
    public float fallDeathY = -4f;
    [Tooltip("Share of the full blood bar lost when Foxy falls into a pit (0.5 = half). Foxy then goes back to " +
             "the last checkpoint (or the start). With no more blood than that left, the fall is fatal.")]
    [Range(0f, 1f)] public float fallDamageShare = 0.5f;
    public float respawnDelay = 1.2f;
    [Tooltip("Safety cap (seconds) while waiting for the death pose; the dialog opens as soon as the clip finishes.")]
    public float deathPoseTime = 2f;
    [Tooltip("Reload the level Respawn Delay after dying (campaign). Endless Mode turns this off and shows its " +
             "Game Over screen instead (it listens to Died).")]
    public bool reloadOnDeath = true;
    /// Raised once when Foxy dies (blood ran out or fell into a pit).
    public event System.Action Died;

    [Tooltip("Run speed multiplier while crouching: Down + Left/Right creeps along, still low.")]
    public float crouchSpeedMultiplier = 0.5f;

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

    /// The physics body's position, read by the gatekeeper (transform can lag one physics step behind).
    public Vector2 BodyPosition => rb != null ? rb.position : (Vector2)transform.position;
    internal bool IsBeingShovedByEagle => eagleShoveSteps > 0;
    public bool IsInvulnerable => invulnerableTimer > 0f;
    /// Two-player mode: frozen in place (mid-air too) while the villain builds.
    public bool IsFrozen => frozen;
    /// The green potion's turn-over animation is playing (drawn by a child copy of the sprite).
    public bool IsTurning => turnTimer > 0f;

    [Header("Shop power-ups")]
    [Tooltip("Up/down speed while the red potion makes Foxy fly.")]
    public float flySpeed = 6.5f;

    public bool IsFlying => flyingTimeLeft > 0f;
    public bool IsShielded => shieldTimeLeft > 0f;
    public bool HasSword => swordTimeLeft > 0f;
    public bool IsGravityFlipped => flipTimeLeft > 0f;

    /// Seconds left on a shop skill (0 when it isn't active); shown above Foxy by SkillTag.
    public float SkillTimeLeft(ShopItem item) => item switch
    {
        ShopItem.RedPotion => flyingTimeLeft,
        ShopItem.GreenPotion => flipTimeLeft,
        ShopItem.Shield => shieldTimeLeft,
        ShopItem.Sword => swordTimeLeft,
        _ => 0f,
    };

    public float FlyingTimeLeft => flyingTimeLeft;
    public float ShieldTimeLeft => shieldTimeLeft;
    public float SwordTimeLeft => swordTimeLeft;
    public float FlippedTimeLeft => flipTimeLeft;

    Rigidbody2D rb;
    LevelLifeDialog lifeDialog;
    Vector2 lastGroundedPosition;
    Vector2 startPosition, checkpointPosition;   // where a pit fall sends Foxy back to
    bool hasStartPosition, hasCheckpoint;
    CapsuleCollider2D col;
    Animator anim;
    SpriteRenderer sr;
    CameraFollow2D cameraFollow;
    InputAction moveAction, jumpAction, crouchAction, sprintAction;
    bool boostHeld;

    Vector2 move;
    bool jumpHeld, jumpPressed, crouchHeld;
    bool jumpButtonPressed;   // the Jump action itself (XR / scripted), not Up - used to jump off ladders
    bool grounded, jumping, crouching, dead;
    bool frozen;
    int unfrozenFrame = -1;
    Vector2 frozenVelocity;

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
    int eagleShoveSteps;
    float? eagleShoveTargetX;
    bool shieldedHit;   // the last hit was taken by the shield: pushed back, but no hurt pose and no blink
    Vector2 velocityBeforePhysics;
    int facing = 1;

    // Shop power-ups (seconds remaining; 0 = not active).
    public const float FlyDuration = 10f;
    public const float FlipDuration = 10f;
    public const float ShieldDuration = 10f;
    public const float SwordDuration = 12f;

    float flyingTimeLeft, shieldTimeLeft, swordTimeLeft, flipTimeLeft;
    const float LandingSearchDistance = 16f;
    const float LandingSearchStep = 0.25f;
    const float LandingSpeed = 14f;
    Vector2? flipLandingApproach;
    float flipLandingGroundY;
    float flipLandingTime;
    internal bool IsLandingFromFlip => flipLandingApproach.HasValue;
    Transform swordPivot;
    SpriteRenderer swordFx;

    // Pose copy: a child renderer that shows the animated sprite turning over when gravity flips, so the physics
    // body itself never rotates. The real sprite is see-through meanwhile.
    Transform flyPivot;
    SpriteRenderer flySprite;
    Color srColor = Color.white;
    bool gravityPoseFlipped, poseCopyShown;
    float turnTimer;            // > 0 while turning over for a gravity flip
    bool turnToFlipped;
    bool flyingDown;            // red potion: showing the falling jump frame (f-02)
    const float FlipTurnTime = 0.22f;  // seconds to turn over (gravity flip on or off)
    const float FlyAcceleration = 45f; // flight speeds up and slows down over about 0.15 s
    float GravitySign => IsGravityFlipped ? -1f : 1f;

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
    const string DeathStateName = "Hurt";

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        lastGroundedPosition = rb.position;
        col = GetComponent<CapsuleCollider2D>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        cameraFollow = Camera.main?.GetComponent<CameraFollow2D>();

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
            sprintAction = map?.FindAction("Sprint");
        }

        foreach (var p in anim.parameters)
        {
            if (p.nameHash == ClimbId) hasClimbParam = true;
            if (p.nameHash == AirJumpId) hasAirJumpParam = true;
        }

        GameSession.Reset(maxBlood);
        if (!GetComponent<FoxyFeel>()) gameObject.AddComponent<FoxyFeel>();   // dust, squash & stretch, hurt shake
    }

    void OnEnable() { actions?.FindActionMap("Player", false)?.Enable(); }


    public void SetScriptedInput(bool enabled, Vector2 moveInput = default, bool jump = false)
    {
        scripted = enabled;
        scriptedMove = moveInput;
        scriptedJump = jump;
    }

    /// Two-player mode: stops Foxy exactly where they are (physics, animation, timers) and later
    /// carries on with the same speed, so a jump frozen in mid-air finishes after the villain's turn.
    public void SetFrozen(bool value)
    {
        if (frozen == value || rb == null || dead) return;
        frozen = value;
        if (frozen)
        {
            frozenVelocity = rb.linearVelocity;
            rb.simulated = false;
            anim.speed = 0f;
            if (sr) sr.enabled = true;   // don't stay hidden if frozen mid-blink
            move = Vector2.zero;
            jumpHeld = jumpPressed = jumpButtonPressed = false;
        }
        else
        {
            rb.simulated = true;
            rb.linearVelocity = frozenVelocity;
            velocityBeforePhysics = frozenVelocity;
            anim.speed = 1f;
            jumpBufferTimer = 0f;
            unfrozenFrame = Time.frameCount;   // the key that started the turn must not also jump
        }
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
            boostHeld = false;
            return;
        }

        if (moveAction != null)
        {
            move = moveAction.ReadValue<Vector2>();
            jumpHeld = jumpAction != null && jumpAction.IsPressed();
            jumpPressed |= jumpAction != null && jumpAction.WasPressedThisFrame();
            jumpButtonPressed |= jumpAction != null && jumpAction.WasPressedThisFrame();
            crouchHeld = (crouchAction != null && crouchAction.IsPressed()) || move.y < -0.5f;
            boostHeld = sprintAction != null && sprintAction.IsPressed();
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
                // Space no longer jumps (it opens hints): Up / W jumps, below.
                boostHeld = kb.leftShiftKey.isPressed;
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
        if (dead || frozen || Time.timeScale <= 0f || Time.frameCount == unfrozenFrame) return;

        if (!IsLandingFromFlip) ReadInput();
        if (jumpPressed) { jumpBufferTimer = jumpBufferTime; jumpPressed = false; }

        // Variable jump height: releasing Jump while rising cuts the jump short
        // (but a quick tap still gets a readable hop).
        if (jumping) jumpTime += Time.deltaTime;
        if (jumping && !fullJump && !jumpHeld && rb.linearVelocity.y * GravitySign > 0f && jumpTime >= minJumpHoldTime)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpReleaseKeep);
            jumping = false;
        }

        TickPowerUps(Time.deltaTime);

        if (rb.position.y < fallDeathY && !IsFlying)
        {
            // While blinking Foxy is unhurtable: put them back but take no second hit.
            if (IsInvulnerable || TakePitDamage())
                ReturnFromFall();
        }

        UpdateInvulnerability(Time.deltaTime);
        UpdateAnimator();
    }

    /// Blood a pit fall costs: Fall Damage Share of the full bar.
    public int FallDamage => Mathf.CeilToInt(maxBlood * fallDamageShare);

    /// Where a pit fall or a paid revive puts Foxy: the last checkpoint reached, else the start.
    public Vector2 RespawnPoint => hasCheckpoint ? checkpointPosition : hasStartPosition ? startPosition : lastGroundedPosition;

    /// A checkpoint was reached: pit falls bring Foxy back to `feet` from now on.
    internal bool SetCheckpoint(Vector2 feet)
    {
        if (hasCheckpoint && feet.x <= checkpointPosition.x)
            return false;
        checkpointPosition = feet;
        hasCheckpoint = true;
        return true;
    }

    /// Puts Foxy back on the last checkpoint (or the start), with a clean body state (used by pit falls).
    void ReturnFromFall()
    {
        EndClimb();
        MoveTo(RespawnPoint);
        rb.linearVelocity = Vector2.zero;
        velocityBeforePhysics = Vector2.zero;
        coyoteTimer = jumpBufferTimer = 0f;
        jumping = false;
        airBoost = false;
        eagleShoveSteps = 0;
        eagleShoveTargetX = null;
        airJumpsLeft = maxAirJumps;
        grounded = false;
    }

    /// Teleports Foxy's physics body and cuts the camera there, instead of panning across the level.
    void MoveTo(Vector2 position)
    {
        rb.position = position;
        if (cameraFollow != null) cameraFollow.SnapToTarget(position);
    }

    void UpdateInvulnerability(float deltaTime)
    {
        invulnerableTimer = Mathf.Max(0f, invulnerableTimer - deltaTime);
        // The shield's short grace period also blinks, so the player can see they cannot be hurt right now.
        if (sr)
            sr.enabled = !IsInvulnerable || Mathf.Repeat(invulnerableTimer, 0.16f) > 0.06f;
    }

    /// Counts the shop power-ups down and keeps their visuals in sync.
    void TickPowerUps(float deltaTime)
    {
        bool wasFlying = IsFlying;
        bool wasFlipped = IsGravityFlipped;
        flyingTimeLeft = Mathf.Max(0f, flyingTimeLeft - deltaTime);
        shieldTimeLeft = Mathf.Max(0f, shieldTimeLeft - deltaTime);
        swordTimeLeft = Mathf.Max(0f, swordTimeLeft - deltaTime);
        flipTimeLeft = Mathf.Max(0f, flipTimeLeft - deltaTime);

        if (wasFlying && !IsFlying)
        {
            rb.gravityScale = gravityScale;
            // Falling straight down when flight ends is less jarring than keeping the last speed.
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Min(rb.linearVelocity.y, 0f));
        }

        if (wasFlipped && !IsGravityFlipped)
        {
            SetGravityPose(false);
            BeginFlipLanding();
        }

        UpdateSwordFx();
    }

    /// Turns a power-up on (also refreshing its timer when used again).
    public void ActivatePowerUp(ShopItem item)
    {
        if (dead || IsLandingFromFlip)
            return;

        GameAudio.Play(Sfx.PowerUp);
        SkillTag.For(this);
        switch (item)
        {
            case ShopItem.RedPotion:
                ResetMovementForPotion();
                flipTimeLeft = 0f;
                SetGravityPose(false);
                flyingTimeLeft = FlyDuration;
                rb.gravityScale = 0f;   // the current speed eases into flight (FixedUpdate)
                break;
            case ShopItem.GreenPotion:
                ResetMovementForPotion();
                flipTimeLeft = FlipDuration;
                flyingTimeLeft = 0f;
                SetGravityPose(true);
                rb.gravityScale = -gravityScale;
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Max(0f, rb.linearVelocity.y));
                break;
            case ShopItem.Shield:
                shieldTimeLeft = ShieldDuration;
                break;
            case ShopItem.Sword:
                swordTimeLeft = SwordDuration;
                break;
        }
    }

    void ResetMovementForPotion()
    {
        EndClimb();
        grounded = jumping = airBoost = false;
        coyoteTimer = jumpBufferTimer = 0f;
        if (crouching)
        {
            crouching = false;
            SetColliderSize(standSize);
        }
    }

    void BeginFlipLanding()
    {
        ResetMovementForPotion();
        move = Vector2.zero;
        jumpHeld = jumpPressed = jumpButtonPressed = crouchHeld = boostHeld = false;
        rb.linearVelocity = velocityBeforePhysics = Vector2.zero;
        Vector2 origin = rb.position;
        Vector2 scale = transform.lossyScale;
        var shape = new Vector2(col.size.x * Mathf.Abs(scale.x), col.size.y * Mathf.Abs(scale.y));
        Vector2 offset = transform.TransformVector(col.offset);
        var landingFilter = solidFilter;
        landingFilter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));

        for (int side = -1; side <= 1; side += 2)
        {
            for (float distance = LandingSearchStep; distance <= LandingSearchDistance; distance += LandingSearchStep)
            {
                float x = origin.x + side * distance;
                if (!TryLandingGround(x, origin.y, shape.x * 0.4f, landingFilter, out float groundY))
                    continue;

                var approach = new Vector2(x, Mathf.Max(origin.y - 1f, groundY + 0.18f));
                var landing = new Vector2(x, groundY + 0.1f);
                if (!LandingPathClear(origin + offset, approach + offset, shape, landingFilter) ||
                    !LandingPathClear(approach + offset, landing + offset, shape, landingFilter))
                    continue;

                flipLandingApproach = approach;
                flipLandingGroundY = groundY;
                flipLandingTime = distance / LandingSpeed + 3f;
                return;
            }
        }

        flipLandingApproach = null;
        ReturnFromFall();
    }

    bool TryLandingGround(float x, float fromY, float halfWidth, ContactFilter2D filter, out float groundY)
    {
        groundY = float.NegativeInfinity;
        float lowest = float.PositiveInfinity;
        for (int probe = -1; probe <= 1; probe++)
        {
            var origin = new Vector2(x + probe * halfWidth, fromY + 0.08f);
            int count = Physics2D.Raycast(origin, Vector2.down, filter, hits, origin.y - fallDeathY);
            bool found = false;
            for (int index = 0; index < count; index++)
            {
                var hit = hits[index];
                if (hit.collider == col || hit.collider == ignoredPlatform) continue;
                if (hit.normal.y < 0.5f || hit.distance <= 0f || UnsafeLandingCollider(hit.collider)) break;
                groundY = Mathf.Max(groundY, hit.point.y);
                lowest = Mathf.Min(lowest, hit.point.y);
                found = true;
                break;
            }
            if (!found) return false;
        }
        return groundY - lowest <= 0.4f;
    }

    bool LandingPathClear(Vector2 from, Vector2 to, Vector2 shape, ContactFilter2D filter)
    {
        Vector2 delta = to - from;
        filter.useTriggers = true;
        int count = Physics2D.CapsuleCast(from, shape - Vector2.one * 0.06f, CapsuleDirection2D.Vertical,
            0f, delta.normalized, filter, hits, delta.magnitude);
        for (int index = 0; index < count; index++)
        {
            var obstacle = hits[index].collider;
            if (obstacle == col || obstacle == ignoredPlatform) continue;
            if (!obstacle.isTrigger || UnsafeLandingCollider(obstacle)) return false;
        }
        return true;
    }

    static bool UnsafeLandingCollider(Collider2D surface) =>
        surface.GetComponentInParent<Hazard>() != null || surface.GetComponentInParent<EnemyBase>() != null;

    bool GuideFlipLanding(float step)
    {
        Vector2 approach = flipLandingApproach.Value;
        Vector2 delta = approach - rb.position;
        bool aligned = Mathf.Abs(delta.x) < 0.02f;
        if (aligned && grounded && rb.position.y <= flipLandingGroundY + 0.12f)
        {
            flipLandingApproach = null;
            rb.linearVelocity = velocityBeforePhysics = Vector2.zero;
            return true;
        }

        flipLandingTime -= step;
        if (flipLandingTime <= 0f || rb.position.y < fallDeathY)
        {
            flipLandingApproach = null;
            ReturnFromFall();
            return true;
        }

        rb.gravityScale = aligned ? gravityScale : 0f;
        rb.linearVelocity = velocityBeforePhysics = aligned
            ? new Vector2(delta.x / step, Mathf.Clamp(rb.linearVelocity.y, -maxFallSpeed, 0f))
            : Vector2.ClampMagnitude(delta / step, LandingSpeed);
        return true;
    }

    /// Standing height, used to place the shield/sword effects above Foxy.
    float EffectTopHeight() => standSize.y;

    /// Ends every timed effect (used on death and on scene restart).
    void ClearPowerUps()
    {
        flyingTimeLeft = shieldTimeLeft = swordTimeLeft = flipTimeLeft = 0f;
        flipLandingApproach = null;
        SetGravityPose(false);
        turnTimer = 0f;
        HidePoseCopy();
        if (swordPivot != null) swordPivot.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        actions?.FindActionMap("Player", false)?.Disable();
        if (flySprite != null) flySprite.enabled = false;
    }

    void UpdateSwordFx()
    {
        if (swordTimeLeft <= 0f)
        {
            if (swordPivot != null) swordPivot.gameObject.SetActive(false);
            return;
        }

        if (swordPivot == null)
        {
            var go = new GameObject("Sword FX");
            go.transform.SetParent(transform, false);
            swordPivot = go.transform;
            swordFx = new GameObject("Sprite").AddComponent<SpriteRenderer>();
            swordFx.transform.SetParent(swordPivot, false);
            swordFx.sprite = Resources.Load<Sprite>("ShopUI/fx_sword") ?? Resources.Load<Sprite>("ShopUI/item_sword");
            if (sr != null) swordFx.sortingLayerID = sr.sortingLayerID;
            swordFx.sortingOrder = sr != null ? sr.sortingOrder + 1 : 21;
        }

        swordPivot.gameObject.SetActive(true);
        // The sword hovers in front of Foxy and swings gently; it mirrors with the facing direction.
        float swing = Mathf.Sin(Time.time * 9f) * 18f;
        swordPivot.localPosition = new Vector3(0.55f * facing, EffectTopHeight() * 0.8f * GravitySign, 0f);
        swordPivot.localRotation = Quaternion.Euler(0f, 0f, facing > 0 ? -35f + swing : 35f - swing);
        swordPivot.localScale = new Vector3(facing > 0 ? 1f : -1f, 1f, 1f);
    }

    void FixedUpdate()
    {
        if (dead || frozen) return;
        float dt = Time.fixedDeltaTime;

        grounded = CheckGround();
        if (grounded && !IsGravityFlipped && !IsFlying && rb.position.y > fallDeathY)
        {
            lastGroundedPosition = rb.position;
            if (!hasStartPosition) { startPosition = rb.position; hasStartPosition = true; }
        }
        if (grounded && rb.linearVelocity.y * GravitySign <= 0.01f) jumping = false;
        coyoteTimer = grounded ? coyoteTime : coyoteTimer - dt;
        jumpBufferTimer -= dt;
        hurtTimer -= dt;

        bool stunned = hurtTimer > 0f;
        RestoreIgnoredPlatform();

        if (eagleShoveSteps > 0)
        {
            Vector2 shoveVelocity = rb.linearVelocity;
            shoveVelocity.x = (eagleShoveTargetX.Value - rb.position.x) / (eagleShoveSteps * dt);
            rb.gravityScale = gravityScale * GravitySign;
            rb.linearVelocity = velocityBeforePhysics = shoveVelocity;
            eagleShoveSteps--;
            return;
        }
        if (eagleShoveTargetX.HasValue)
        {
            rb.linearVelocity = new Vector2(0f, IsFlying ? 0f : rb.linearVelocity.y);
            eagleShoveTargetX = null;
            if (IsLandingFromFlip) BeginFlipLanding();
        }

        if (IsLandingFromFlip && GuideFlipLanding(dt)) return;

        // ---- red potion: free flight (no gravity), steer left/right and up/down.
        if (IsFlying)
        {
            EndClimb();
            climbing = false;
            jumping = false;
            rb.gravityScale = 0f;

            // Leaving flight cancels crouch, but the collider must be restored once, not every frame.
            if (crouching)
            {
                crouching = false;
                SetColliderSize(standSize);
            }

            if (stunned)
            {
                velocityBeforePhysics = rb.linearVelocity;
                return;
            }

            float steer = Mathf.Abs(move.x) > 0.2f ? Mathf.Sign(move.x) : 0f;
            float lift = Mathf.Abs(move.y) > 0.2f ? Mathf.Sign(move.y) : 0f;
            if (steer != 0f) facing = (int)steer;

            var fly = new Vector2(steer * runSpeed, lift * flySpeed);
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, fly, FlyAcceleration * dt);
            velocityBeforePhysics = rb.linearVelocity;
            return;
        }

        // ---- ladders
        if (climbing && (stunned || ladder == null)) EndClimb();
        if (!climbing && !stunned && !IsGravityFlipped && ladder != null && WantsToClimb()) StartClimb();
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

        bool wantCrouch = !stunned && grounded && crouchHeld && !autoRun && !IsFlying;
        if (wantCrouch != crouching)
        {
            if (wantCrouch || CanStandUp())
            {
                crouching = wantCrouch;
                SetColliderSize(crouching ? crouchSize : standSize);
            }
        }
        if (inputX != 0f) facing = (int)inputX;   // crouching too: Down + Left/Right creeps along (slower, see below)

        if (grounded) { airJumpsLeft = maxAirJumps; airBoost = false; }
        if (stunned) airBoost = false;

        // Power boost: holding Sprint (Shift) spends cherry power to run faster while moving.
        bool boosting = boostHeld && !stunned && !crouching && inputX != 0f && GameSession.DrainPower(boostDrainPerSecond * dt);
        float speed = runSpeed * (boosting ? boostSpeedMultiplier : 1f) * (crouching ? crouchSpeedMultiplier : 1f);

        Vector2 v = rb.linearVelocity;
        if (!stunned)
        {
            if (airBoost)
            {
                // After a double jump: faster in the air, and keep the momentum when no key is held.
                if (inputX != 0f) v.x = Mathf.MoveTowards(v.x, inputX * speed * airJumpSpeedMultiplier, airAcceleration * dt);
            }
            else
            {
                float accel = (grounded ? groundAcceleration : airAcceleration) * (boosting ? boostSpeedMultiplier : 1f);
                v.x = Mathf.MoveTowards(v.x, inputX * speed, accel * dt);
            }
        }

        // Jump (buffered + coyote time), or a double jump in mid-air
        if (!stunned && jumpBufferTimer > 0f && !crouching)
        {
            if (coyoteTimer > 0f)
            {
                v.y = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y) * gravityScale * jumpHeight * BoostedJump()) * (IsGravityFlipped ? -1f : 1f);
                if (logJumps) Debug.Log($"[Foxy] Jump! vy={v.y:F1}");
                StartJump();
                fullJump = false;
            }
            else if (airJumpsLeft > 0)
            {
                airJumpsLeft--;
                v.y = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y) * gravityScale * airJumpHeight * BoostedJump()) * (IsGravityFlipped ? -1f : 1f);
                if (inputX != 0f)
                {
                    // Left/right held: boost forward and play the roll spin.
                    facing = (int)inputX;
                    v.x = inputX * speed * airJumpSpeedMultiplier;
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

        // Green potion flips gravity: normal = +gravityScale, flipped = -gravityScale.
        float gravSign = GravitySign;

        if (grounded && !jumping && !stunned)
        {
            // Stick to the surface, walk along slopes, and don't slide down them when idle.
            rb.gravityScale = 0f;
            Vector2 along = new Vector2(groundNormal.y, -groundNormal.x);
            if (IsGravityFlipped) along = -along;   // hanging from a ceiling must not mirror left/right
            v = keepSpeedOnSlopes ? along * (v.x / along.x) : along * v.x;
        }
        else
        {
            // Lighter gravity around the apex while Jump is held: a little hang time,
            // so the jump and fall poses are clearly visible.
            bool nearApex = !stunned && jumpHeld && Mathf.Abs(v.y) < apexSpeedThreshold;
            rb.gravityScale = (nearApex ? apexGravityMultiplier : 1f) * gravityScale * gravSign;
        }

        // Clamp the fall speed along the current "down" direction.
        v.y = gravSign > 0f ? Mathf.Max(v.y, -maxFallSpeed) : Mathf.Min(v.y, maxFallSpeed);
        rb.linearVelocity = v;
        velocityBeforePhysics = v;
    }

    /// Jump height multiplier: boosted (and paid for with power) while Sprint is held and there is enough power.
    float BoostedJump() => boostHeld && GameSession.TrySpendPower(boostJumpCost) ? boostJumpMultiplier : 1f;

    void StartJump()
    {
        GameAudio.Play(Sfx.Jump);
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
        rb.gravityScale = IsGravityFlipped ? -gravityScale : gravityScale;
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
        Vector2 down = IsGravityFlipped ? Vector2.up : Vector2.down;
        Vector2 up = -down;
        if (rb.linearVelocity.y * GravitySign > 0.1f && jumping) return false;

        if (IsGravityFlipped && cameraFollow != null && (cameraFollow.unboundedX || !cameraFollow.wallsAtLimits))
        {
            float ceiling = cameraFollow.maxTop;
            if (cameraFollow.limitToBackground != null)
                ceiling = Mathf.Min(ceiling, cameraFollow.limitToBackground.bounds.max.y);

            if (rb.position.y >= ceiling - 0.08f)
            {
                rb.position = new Vector2(rb.position.x, ceiling);
                groundNormal = Vector2.down;
                return true;
            }
        }

        int n = col.Cast(down, solidFilter, hits, 0.08f);
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (h.collider.isTrigger || Vector2.Dot(h.normal, up) < 0.5f) continue;
            groundNormal = h.normal;
            return true;
        }
        groundNormal = up;
        return false;
    }

    bool CanStandUp()
    {
        float extra = standSize.y - crouchSize.y;
        int n = col.Cast(Vector2.up * GravitySign, solidFilter, hits, extra);
        for (int i = 0; i < n; i++)
            if (!hits[i].collider.isTrigger && hits[i].collider.GetComponent<PlatformEffector2D>() == null) return false;
        return true;
    }

    void SetColliderSize(Vector2 size)
    {
        // The collider stays a standing capsule while flying too: the visual pose is handled
        // by a separate child sprite, so the physics body never changes shape mid-power-up.
        col.direction = CapsuleDirection2D.Vertical;
        col.size = size;
        col.offset = new Vector2(0f, size.y * (gravityPoseFlipped ? -0.5f : 0.5f));
    }

    void SetGravityPose(bool flipped)
    {
        if (gravityPoseFlipped == flipped)
            return;

        var oldOffset = col.offset;
        gravityPoseFlipped = flipped;
        SetColliderSize(col.size);
        rb.position += (Vector2)transform.TransformVector(oldOffset - col.offset);
        if (sr != null)
            sr.flipY = flipped;
        turnTimer = FlipTurnTime;   // the pose copy turns Foxy over instead of the sprite snapping upside down
        turnToFlipped = flipped;
    }

    void LateUpdate()
    {
        // Red potion: the jump frames over whatever the animator chose: f-02 moving down, f-01 otherwise.
        if (IsFlying && sr != null && FlyFrame.Up != null)
        {
            float vy = rb.linearVelocity.y;
            if (vy < -0.5f) flyingDown = true;
            else if (vy > -0.1f) flyingDown = false;   // a small gap so it doesn't flicker while slowing down
            sr.sprite = FlyFrame.For(flyingDown);
        }
        UpdatePoseCopy(Time.deltaTime);
    }

    /// Green potion: Foxy turns over (squashes through flat) instead of snapping upside down, drawn by a child
    /// copy of the sprite turned around the sprite's centre.
    void UpdatePoseCopy(float dt)
    {
        if (sr == null || sr.sprite == null)
            return;

        turnTimer = Mathf.Max(0f, turnTimer - dt);
        if (turnTimer <= 0f)
        {
            HidePoseCopy();
            return;
        }

        if (flySprite == null)
        {
            flyPivot = new GameObject("Pose Copy").transform;
            flyPivot.SetParent(transform, false);
            flySprite = new GameObject("Sprite").AddComponent<SpriteRenderer>();
            flySprite.transform.SetParent(flyPivot, false);
        }

        if (!poseCopyShown)
        {
            if (sr.color.a > 0f) srColor = sr.color;
            poseCopyShown = true;
        }
        sr.color = new Color(srColor.r, srColor.g, srColor.b, 0f);

        // Centre of the sprite as the body draws it now, and the copy drawn upright around that centre.
        Vector2 c = sr.sprite.bounds.center;
        float cx = sr.flipX ? -c.x : c.x;
        float cy = sr.flipY ? -c.y : c.y;
        flyPivot.localPosition = new Vector3(cx, cy, 0f);
        flyPivot.localRotation = Quaternion.identity;
        float yScale = gravityPoseFlipped ? -1f : 1f;
        if (turnTimer > 0f)
        {
            float from = turnToFlipped ? 1f : -1f;
            yScale = Mathf.Lerp(from, -from, Mathf.SmoothStep(0f, 1f, 1f - turnTimer / FlipTurnTime));
        }
        flyPivot.localScale = new Vector3(1f, yScale, 1f);
        flySprite.transform.localPosition = new Vector3(-cx, -c.y, 0f);

        flySprite.enabled = sr.enabled;   // keeps the hurt blink
        flySprite.sprite = sr.sprite;
        flySprite.flipX = sr.flipX;
        flySprite.flipY = false;
        flySprite.sortingLayerID = sr.sortingLayerID;
        flySprite.sortingOrder = sr.sortingOrder;
        flySprite.color = srColor;
    }

    void HidePoseCopy()
    {
        if (flySprite != null)
            flySprite.enabled = false;
        if (poseCopyShown && sr != null)
            sr.color = srColor;
        poseCopyShown = false;
    }

    void UpdateAnimator()
    {
        if (sr) sr.flipX = facing < 0;

        anim.SetFloat(SpeedId, (grounded || IsFlying) ? Mathf.Abs(rb.linearVelocity.x) : 0f);
        anim.SetFloat(VelYId, rb.linearVelocity.y * GravitySign);
        anim.SetBool(GroundedId, grounded);
        anim.SetBool(CrouchId, crouching);
        anim.SetBool(LookUpId, false);   // Up arrow is Jump, so the look-up pose is not used
        anim.SetBool(HurtId, (hurtTimer > 0f && !shieldedHit) || dead);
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

        // Sword: every enemy Foxy touches dies with its normal death effect.
        if (HasSword)
        {
            if (enemy.CanBeDefeated) enemy.Stomp();
            return;
        }

        bool fromFeet = IsGravityFlipped
            ? col.bounds.max.y <= c.collider.bounds.min.y + 0.3f
            : col.bounds.min.y >= c.collider.bounds.max.y - 0.3f;
        if (fromFeet && velocityBeforePhysics.y * GravitySign <= 0.5f)
        {
            if (enemy.CanBeDefeated) enemy.Stomp();
            jumping = jumpHeld;   // holding Jump gives a higher bounce
            if (!IsFlying)
                rb.gravityScale = gravityScale * GravitySign;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, stompBounce * GravitySign);
            velocityBeforePhysics = rb.linearVelocity;
        }
        else
        {
            float side = Mathf.Sign(transform.position.x - enemy.transform.position.x);
            if (enemy.HarmsPlayer)
                TakeDamage(enemy.Damage, side == 0 ? -facing : side);
        }
    }

    /// Takes `amount` blood. side: +1 knocks Foxy to the right, -1 to the left.
    public void TakeDamage(int amount, float side)
    {
        if (!CanTakeHit()) return;
        EndClimb();

        bool shielded = IsShielded;
        if (!shielded)
        {
            GameSession.SetBlood(GameSession.Blood - Mathf.Max(0, amount));
            if (GameSession.Blood <= 0) { Die(); return; }
            GameAudio.Play(Sfx.Hurt);
        }

        shieldedHit = shielded;
        hurtTimer = shielded ? hurtStunTime * 0.5f : hurtStunTime;
        invulnerableTimer = shielded ? 0.4f : invulnerableTime;
        jumping = false;
        crouching = false;
        SetColliderSize(standSize);
        if (!IsFlying)
            rb.gravityScale = gravityScale * GravitySign;
        rb.linearVelocity = new Vector2(side * knockback.x, knockback.y * GravitySign);
        velocityBeforePhysics = rb.linearVelocity;
        facing = side > 0 ? -1 : 1;   // face the thing that hit us
    }

    /// True when a new hit may land. While the hit blink plays (Invulnerable Time, or the shield's short grace)
    /// every source - enemies, spikes and pits - is ignored; once it ends, Foxy can be hurt again.
    bool CanTakeHit() => !dead && Time.timeScale > 0f && !IsInvulnerable;

    /// A pit fall costs FallDamage blood (half the bar), with a knockback-free stun, in Story and Endless alike.
    /// Returns false when that was fatal (Foxy had no more than that left): Foxy died.
    bool TakePitDamage()
    {
        int damage = FallDamage;
        if (GameSession.Blood <= damage)
        {
            Die();
            // Hold the body still out of sight; a revive puts Foxy on the checkpoint.
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            return false;
        }

        EndClimb();
        GameSession.SetBlood(GameSession.Blood - damage);
        GameAudio.Play(Sfx.Hurt);
        shieldedHit = false;
        hurtTimer = hurtStunTime;
        invulnerableTimer = invulnerableTime;
        jumping = false;
        crouching = false;
        SetColliderSize(standSize);
        rb.linearVelocity = Vector2.zero;
        velocityBeforePhysics = Vector2.zero;
        return true;
    }

    internal bool ShoveFromEagle(float targetX)
    {
        if (dead || Time.timeScale <= 0f || frozen || IsBeingShovedByEagle || rb.position.x <= targetX)
            return false;
        EndClimb();
        jumping = false;
        crouching = false;
        SetColliderSize(standSize);
        const float travelTime = 0.36f;
        eagleShoveSteps = Mathf.CeilToInt(travelTime / Time.fixedDeltaTime);
        eagleShoveTargetX = targetX;
        hurtTimer = Mathf.Max(hurtTimer, eagleShoveSteps * Time.fixedDeltaTime + 0.12f);
        shieldedHit = false;
        jumpBufferTimer = 0f;
        facing = 1;
        rb.linearVelocity = new Vector2(0f, 6f * GravitySign);
        velocityBeforePhysics = rb.linearVelocity;
        return true;
    }

    public void Die()
    {
        if (dead || Time.timeScale <= 0f) return;
        EndClimb();
        dead = true;
        GameAudio.Play(Sfx.Hurt);
        GameSession.SetBlood(0);
        if (sr) sr.enabled = true;
        anim.SetBool(HurtId, true);
        anim.SetFloat(SpeedId, 0f);
        rb.gravityScale = gravityScale;
        col.enabled = false;
        ClearPowerUps();
        if (sr) sr.color = new Color(srColor.r, srColor.g, srColor.b, 1f);
        Died?.Invoke();
        if (lifeDialog == null)
            lifeDialog = FindAnyObjectByType<LevelLifeDialog>();
        if (reloadOnDeath && lifeDialog != null && lifeDialog.gameObject.scene == gameObject.scene)
        {
            rb.linearVelocity = Vector2.zero;
            // Let the hurt/death animation finish before asking about reviving.
            StartCoroutine(ShowDeathDialogAfterPose());
            return;
        }

        rb.linearVelocity = new Vector2(0f, rb.position.y < fallDeathY ? 0f : 9f);
        if (reloadOnDeath) Invoke(nameof(Respawn), respawnDelay);
    }

    /// Waits for the death pose to play out, then shows the revive dialog.
    IEnumerator ShowDeathDialogAfterPose()
    {
        if (anim == null)
        {
            lifeDialog?.Show(this);
            yield break;
        }

        // 1) Wait until the Animator has actually switched into the death pose.
        float guard = 0f;
        while (guard < deathPoseTime && !anim.GetCurrentAnimatorStateInfo(0).IsName(DeathStateName))
        {
            guard += Time.unscaledDeltaTime;
            yield return null;
        }

        // 2) Let one full pass of that clip play (+ a small beat so the last frame reads).
        float clipLength = anim.GetCurrentAnimatorStateInfo(0).length;
        float holdFor = Mathf.Min(clipLength + 0.25f, deathPoseTime);

        float waited = 0f;
        while (waited < holdFor)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        // The player may already have been revived through another path.
        if (!dead || lifeDialog == null)
            yield break;

        lifeDialog.Show(this);
    }

    public bool TryRevive(int gemCost)
    {
        if (!dead || !GameSession.TrySpendGems(gemCost))
            return false;

        CancelInvoke(nameof(Respawn));
        rb.gravityScale = gravityScale;
        MoveTo(RespawnPoint);
        rb.linearVelocity = Vector2.zero;
        velocityBeforePhysics = Vector2.zero;
        hurtTimer = jumpBufferTimer = coyoteTimer = 0f;
        eagleShoveSteps = 0;
        eagleShoveTargetX = null;
        shieldedHit = false;
        ClearPowerUps();
        invulnerableTimer = 5f;
        crouching = jumping = grounded = airBoost = false;
        airJumpsLeft = maxAirJumps;
        SetColliderSize(standSize);
        col.enabled = true;
        anim.SetBool(HurtId, false);
        dead = false;
        GameSession.SetBlood(maxBlood);
        return true;
    }

    void Respawn() => SceneReload.Current();
}
