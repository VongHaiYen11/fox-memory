using UnityEngine;

/// Game feel for Foxy, in every scene (FoxyController adds it): dust while running, a puff on take-off and
/// landing, a short squash & stretch, and a small camera shake when Foxy is hurt.
/// Squash & stretch is drawn by a child copy of Foxy's sprite scaled around the feet (Foxy's own transform
/// carries the collider, so it is never scaled); the copy is only used for the few frames the effect lasts.
[DefaultExecutionOrder(150)]   // after FoxyController's LateUpdate has chosen this frame's sprite
public class FoxyFeel : MonoBehaviour
{
    [Header("Dust")]
    public Color dustColor = new Color32(236, 224, 200, 220);
    [Tooltip("Run dust while grounded and faster than this (world units / s).")]
    public float runDustSpeed = 3.5f;
    public float runDustInterval = 0.11f;
    [Tooltip("Landings faster than this (falling speed) puff and squash.")]
    public float landSpeed = 6f;

    [Header("Squash & stretch")]
    public Vector2 landSquash = new Vector2(1.22f, 0.8f);
    public Vector2 jumpStretch = new Vector2(0.84f, 1.18f);
    public float recover = 16f;

    [Header("Shake")]
    public float hurtShake = 0.16f;
    public float hurtShakeTime = 0.22f;

    FoxyController foxy;
    Rigidbody2D rb;
    SpriteRenderer sr;
    bool wasGrounded = true;
    float lastVy, lastVx, dustTimer;
    int lastBlood = -1;

    Vector2 scale = Vector2.one;
    Transform pivot;
    SpriteRenderer copy;
    bool copyShown;
    float hiddenAlpha = 1f;

    void Awake()
    {
        foxy = GetComponent<FoxyController>();
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
    }

    void OnDisable() => HideCopy();

    void Update()
    {
        if (!foxy || !rb) return;

        // Hurt: blood dropped while alive (enemies, spikes, pits) -> shake. Death has its own moment.
        int blood = GameSession.Blood;
        if (lastBlood >= 0 && blood < lastBlood && !foxy.IsDead)
            CameraFollow2D.ShakeMain(hurtShake, hurtShakeTime);
        lastBlood = blood;

        if (foxy.IsDead || foxy.IsFrozen || Time.timeScale <= 0f) { wasGrounded = foxy.IsGrounded; return; }

        bool special = foxy.IsFlying || foxy.IsClimbing || foxy.IsGravityFlipped;
        bool grounded = foxy.IsGrounded;
        Vector2 v = rb.linearVelocity;
        Vector2 feet = rb.position;

        if (!special)
        {
            if (grounded && !wasGrounded && lastVy < -landSpeed)
            {
                float k = Mathf.InverseLerp(landSpeed, 16f, -lastVy);
                Puff(feet, 4 + Mathf.RoundToInt(k * 4f), 1.6f + k * 1.4f);
                Kick(Vector2.Lerp(Vector2.one, landSquash, 0.5f + 0.5f * k));
            }
            else if (!grounded && wasGrounded && v.y > 2f)
            {
                Puff(feet, 3, 1.2f);
                Kick(jumpStretch);
            }
            else if (!grounded && v.y > 2f && lastVy < 1f && v.y - lastVy > 4f)
            {
                // Double jump in the air: a small ring under the feet.
                Ring(feet);
                Kick(jumpStretch);
            }

            if (grounded && Mathf.Abs(v.x) > runDustSpeed)
            {
                dustTimer -= Time.deltaTime;
                if (dustTimer <= 0f)
                {
                    dustTimer = runDustInterval * Mathf.Lerp(1.3f, 0.7f, Mathf.InverseLerp(runDustSpeed, 11f, Mathf.Abs(v.x)));
                    RunDust(feet, Mathf.Sign(v.x));
                }
                // Turning around at speed: a skid puff.
                if (Mathf.Abs(lastVx) > runDustSpeed && Mathf.Sign(lastVx) != Mathf.Sign(v.x)) Puff(feet, 3, 1f);
            }
            else dustTimer = 0f;
        }

        wasGrounded = grounded;
        lastVy = v.y;
        lastVx = v.x;
    }

    // ------------------------------------------------------------------ dust
    void RunDust(Vector2 feet, float dir)
    {
        var spec = DustSpec(Random.value < 0.5f ? 2 : 1, 0.32f);
        PixelParticles.Instance.Emit(spec, feet + new Vector2(-dir * 0.35f, 0.06f),
            new Vector2(-dir * Random.Range(0.4f, 1.1f), Random.Range(0.5f, 1.2f)));
    }

    void Puff(Vector2 feet, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            var spec = DustSpec(i < 2 ? 3 : 2, Random.Range(0.3f, 0.45f));
            PixelParticles.Instance.Emit(spec, feet + new Vector2(side * Random.Range(0.1f, 0.4f), 0.06f),
                new Vector2(side * speed * Random.Range(0.6f, 1.2f), Random.Range(0.3f, 1.1f)));
        }
    }

    void Ring(Vector2 feet)
    {
        for (int i = 0; i < 6; i++)
        {
            float a = Mathf.PI * (i / 5f);   // a half circle opening downwards
            var dir = new Vector2(Mathf.Cos(a), -Mathf.Sin(a) * 0.5f);
            PixelParticles.Instance.Emit(DustSpec(2, 0.3f), feet + dir * 0.2f, dir * 2.2f);
        }
    }

    PixelParticles.Spec DustSpec(int size, float life) => new PixelParticles.Spec
    {
        sprite = PixelSprites.Dot(size),
        color = dustColor,
        life = life,
        gravity = -0.6f,   // dust drifts up a little as it slows
        drag = 4f,
        order = sr ? sr.sortingOrder - 1 : 19,
    };

    // ------------------------------------------------------------------ squash & stretch
    void Kick(Vector2 s) => scale = s;

    void LateUpdate()
    {
        scale = Vector2.Lerp(scale, Vector2.one, 1f - Mathf.Exp(-recover * Time.deltaTime));
        bool blocked = !foxy || !sr || !sr.sprite || foxy.IsDead || foxy.IsTurning || foxy.IsGravityFlipped || foxy.IsFlying;
        if (blocked || (scale - Vector2.one).sqrMagnitude <= 0.0004f)
        {
            scale = Vector2.one;
            if (copyShown) HideCopy();
            return;
        }
        if (!copyShown && sr.color.a <= 0f) return;   // something else is hiding Foxy's sprite

        if (!copy)
        {
            pivot = new GameObject("Squash Pivot").transform;
            pivot.SetParent(transform, false);
            copy = new GameObject("Sprite").AddComponent<SpriteRenderer>();
            copy.transform.SetParent(pivot, false);
        }
        if (!copyShown)
        {
            hiddenAlpha = sr.color.a;
            copyShown = true;
        }
        var c = sr.color;
        sr.color = new Color(c.r, c.g, c.b, 0f);

        pivot.localPosition = Vector3.zero;   // Foxy's pivot is at the feet
        pivot.localScale = new Vector3(scale.x, scale.y, 1f);
        copy.enabled = sr.enabled;            // keeps the hurt blink
        copy.sprite = sr.sprite;
        copy.flipX = sr.flipX;
        copy.flipY = sr.flipY;
        copy.sortingLayerID = sr.sortingLayerID;
        copy.sortingOrder = sr.sortingOrder;
        copy.sharedMaterial = sr.sharedMaterial;
        copy.color = new Color(c.r, c.g, c.b, hiddenAlpha);
    }

    void HideCopy()
    {
        if (copy) copy.enabled = false;
        if (copyShown && sr)
        {
            var c = sr.color;
            sr.color = new Color(c.r, c.g, c.b, hiddenAlpha);
        }
        copyShown = false;
    }
}
