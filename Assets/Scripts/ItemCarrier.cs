using UnityEngine;

/// Put on an enemy (frog, eagle...) to make it carry a memory item, and make it stand out:
/// - a glowing golden outline around its sprite (follows its animation), gently pulsing
/// - a "blink-blink": every couple of seconds the whole enemy flashes bright gold-white twice
/// - a light golden tint and little stars twinkling around it
/// When it is defeated the item pops out (see DroppedItem) and stays until Foxy picks it up.
public class ItemCarrier : MonoBehaviour
{
    public GameObject itemPrefab;

    [Header("Outline")]
    public Color outlineColor = new Color(1f, 0.84f, 0.25f);
    [Tooltip("Outline opacity pulses between these two values.")]
    public Vector2 outlineAlpha = new Vector2(0.45f, 1f);
    [Tooltip("Adds a fainter second ring outside the outline, like a soft glow.")]
    public bool outerGlow = true;
    public float pulsePeriod = 0.9f;

    [Header("Blink-blink flash")]
    public Color flashColor = new Color(1f, 0.97f, 0.78f);
    [Range(0f, 1f)] public float flashStrength = 0.85f;
    [Tooltip("Seconds from one blink-blink to the next (0 = no flashing).")]
    public float flashEvery = 1.6f;
    public int flashCount = 2;
    [Tooltip("Seconds between the flashes inside one blink-blink.")]
    public float flashGap = 0.18f;
    [Tooltip("How long each flash takes to fade out.")]
    public float flashFade = 0.14f;

    [Header("Tint")]
    public Color tintColor = new Color(1f, 0.85f, 0.45f);
    [Range(0f, 1f)] public float tintStrength = 0.3f;

    [Header("Twinkle")]
    public Sprite[] sparkleFrames;
    public float sparkleFps = 14f;
    public Vector2 sparkleDelay = new Vector2(0.25f, 0.8f);

    public float pixelsPerUnit = 16f;

    EnemyBase enemy;
    SpriteRenderer sr;
    Collider2D col;
    SpriteRenderer sparkle;
    Vector3 sparkleOffset;
    float nextSparkle, sparkleTime = -1f;

    SpriteRenderer[] rings;
    float[] ringWeight;
    SpriteRenderer flash;
    float phase;

    void Awake()
    {
        enemy = GetComponent<EnemyBase>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        if (enemy) enemy.Died += Drop;
        else Debug.LogWarning($"[ItemCarrier] {name} has no enemy script, so it can't drop its item.", this);

        phase = Random.value * 5f;
        BuildOverlays();

        if (sparkleFrames != null && sparkleFrames.Length > 0)
        {
            sparkle = NewRenderer("Carrier Twinkle", 2);
            sparkle.enabled = false;
        }
        nextSparkle = Time.time + Random.Range(sparkleDelay.x, sparkleDelay.y);
    }

    void OnDestroy()
    {
        if (enemy) enemy.Died -= Drop;
    }

    SpriteRenderer NewRenderer(string label, int orderOffset)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingLayerID = sr ? sr.sortingLayerID : 0;
        r.sortingOrder = (sr ? sr.sortingOrder : 0) + orderOffset;
        return r;
    }

    /// Outline = copies of the enemy's silhouette, 1 pixel out in 8 directions (plus a fainter 2-pixel ring),
    /// drawn just behind it. Flash = one silhouette copy drawn on top of it.
    void BuildOverlays()
    {
        if (!sr) return;
        var shader = Shader.Find("FoxMemory/SpriteFill");
        if (!shader) { Debug.LogWarning("[ItemCarrier] FoxMemory/SpriteFill shader not found, no outline.", this); return; }
        var mat = new Material(shader);

        float px = pixelsPerUnit > 0f ? 1f / pixelsPerUnit : 0.0625f;
        var offsets = new System.Collections.Generic.List<(Vector2 o, float w)>();
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (x != 0 || y != 0) offsets.Add((new Vector2(x, y) * px, 1f));
        if (outerGlow)
            foreach (var d in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                offsets.Add((d * 2f * px, 0.4f));

        // Offsets are local, so undo the enemy's scale (frogs are ~0.82) to keep the ring exactly 1 screen pixel wide.
        var s = transform.lossyScale;
        var unscale = new Vector2(Mathf.Abs(s.x) > 1e-4f ? 1f / Mathf.Abs(s.x) : 1f, Mathf.Abs(s.y) > 1e-4f ? 1f / Mathf.Abs(s.y) : 1f);

        rings = new SpriteRenderer[offsets.Count];
        ringWeight = new float[offsets.Count];
        for (int i = 0; i < offsets.Count; i++)
        {
            var r = NewRenderer("Carrier Outline", -1);
            r.sharedMaterial = mat;
            r.transform.localPosition = Vector2.Scale(offsets[i].o, unscale);
            rings[i] = r;
            ringWeight[i] = offsets[i].w;
        }
        flash = NewRenderer("Carrier Flash", 1);
        flash.sharedMaterial = mat;
    }

    void LateUpdate()   // after the Animator has picked this frame's sprite
    {
        float t = Time.time + phase;
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / pulsePeriod);
        float f = FlashAmount(t);

        if (sr) sr.color = Color.Lerp(Color.white, tintColor, tintStrength * pulse);

        if (rings != null)
        {
            float a = Mathf.Max(Mathf.Lerp(outlineAlpha.x, outlineAlpha.y, pulse), f);   // outline flares with each flash
            var c = Color.Lerp(outlineColor, flashColor, f * 0.6f);
            for (int i = 0; i < rings.Length; i++)
            {
                Mirror(rings[i]);
                c.a = a * ringWeight[i];
                rings[i].color = c;
            }
        }
        if (flash)
        {
            Mirror(flash);
            var c = flashColor;
            c.a = f * flashStrength;
            flash.color = c;
        }
        UpdateSparkle();
    }

    /// 0..1: quick bright flashes (flashCount of them) at the start of every flashEvery seconds, each fading out.
    float FlashAmount(float t)
    {
        if (flashEvery <= 0f) return 0f;
        float local = t % flashEvery;
        for (int k = 0; k < flashCount; k++)
        {
            float s = local - k * flashGap;
            if (s >= 0f && s < flashFade) return 1f - s / flashFade;
        }
        return 0f;
    }

    void Mirror(SpriteRenderer r)
    {
        r.sprite = sr.sprite;
        r.flipX = sr.flipX;
        r.flipY = sr.flipY;
        r.enabled = sr.enabled && sr.sprite;
    }

    void UpdateSparkle()
    {
        if (!sparkle) return;
        if (sparkleTime < 0f)
        {
            if (Time.time < nextSparkle) return;
            sparkleTime = 0f;
            var b = col ? col.bounds : new Bounds(transform.position, Vector3.one);
            // a random spot on or just outside the enemy's body
            sparkleOffset = new Vector3(Random.Range(b.min.x - 0.2f, b.max.x + 0.2f),
                                        Random.Range(b.min.y, b.max.y + 0.4f)) - transform.position;
            sparkle.enabled = true;
        }
        sparkle.transform.position = Snap(transform.position + sparkleOffset);

        sparkleTime += Time.deltaTime;
        int n = sparkleFrames.Length;
        int step = (int)(sparkleTime * sparkleFps);
        if (step >= n * 2 - 1)
        {
            sparkle.enabled = false;
            sparkleTime = -1f;
            nextSparkle = Time.time + Random.Range(sparkleDelay.x, sparkleDelay.y);
            return;
        }
        sparkle.sprite = sparkleFrames[step < n ? step : n * 2 - 2 - step];
    }

    void Drop(EnemyBase e)
    {
        if (!itemPrefab) return;
        Vector3 at = col ? col.bounds.center : transform.position;
        var item = Instantiate(itemPrefab, Snap(at), Quaternion.identity);
        item.name = itemPrefab.name + " (dropped)";
        item.AddComponent<DroppedItem>();
        itemPrefab = null;
    }

    Vector3 Snap(Vector3 v)
    {
        if (pixelsPerUnit <= 0f) return v;
        v.x = Mathf.Round(v.x * pixelsPerUnit) / pixelsPerUnit;
        v.y = Mathf.Round(v.y * pixelsPerUnit) / pixelsPerUnit;
        return v;
    }
}
