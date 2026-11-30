using UnityEngine;

/// Put on an enemy (frog, eagle...) to make it carry a memory item, and make it stand out:
/// - a soft golden outline around its sprite (follows its animation) that slowly breathes between faint and medium
/// - a few little stars (sparkleCount) twinkle around it, each at its own random moment and spot
/// When it is defeated the item pops out (see DroppedItem) and stays until Foxy picks it up.
public class ItemCarrier : MonoBehaviour
{
    public GameObject itemPrefab;

    [Header("Outline")]
    public Color outlineColor = new Color(1f, 0.84f, 0.25f);
    [Tooltip("Outline opacity pulses between these two values.")]
    public Vector2 outlineAlpha = new Vector2(0.25f, 0.7f);
    [Tooltip("Adds a fainter second ring outside the outline, like a soft glow.")]
    public bool outerGlow = true;
    [Tooltip("Seconds for one slow breath (faint -> medium -> faint).")]
    public float pulsePeriod = 2f;

    [Header("Twinkle")]
    public Sprite[] sparkleFrames;
    public float sparkleFps = 14f;
    [Tooltip("How many stars twinkle around the enemy (each on its own timer, so they don't blink together).")]
    [Range(1, 5)] public int sparkleCount = 3;
    [Tooltip("Random wait (seconds) before a star twinkles again.")]
    public Vector2 sparkleDelay = new Vector2(0.6f, 1.6f);

    public float pixelsPerUnit = 16f;

    EnemyBase enemy;
    SpriteRenderer sr;
    Collider2D col;
    class Star { public SpriteRenderer r; public Vector3 offset; public float next, time = -1f; }
    Star[] stars;

    SpriteRenderer[] rings;
    float[] ringWeight;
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
            stars = new Star[Mathf.Max(1, sparkleCount)];
            for (int k = 0; k < stars.Length; k++)
            {
                stars[k] = new Star { r = NewRenderer("Carrier Twinkle", 2) };
                stars[k].r.enabled = false;
                // spread the first twinkles out so the stars don't all appear together
                stars[k].next = Time.time + Random.Range(0f, sparkleDelay.y) + k * 0.25f;
            }
        }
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
    /// drawn just behind it.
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
    }

    void LateUpdate()   // after the Animator has picked this frame's sprite
    {
        float t = Time.time + phase;
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / Mathf.Max(0.1f, pulsePeriod));
        pulse = pulse * pulse * (3f - 2f * pulse);   // ease in/out: lingers at faint and medium, like breathing

        if (rings != null)
        {
            float a = Mathf.Lerp(outlineAlpha.x, outlineAlpha.y, pulse);
            var c = outlineColor;
            for (int i = 0; i < rings.Length; i++)
            {
                Mirror(rings[i]);
                c.a = a * ringWeight[i];
                rings[i].color = c;
            }
        }
        UpdateSparkle();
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
        if (stars == null) return;
        foreach (var st in stars) UpdateStar(st);
    }

    void UpdateStar(Star st)
    {
        if (st.time < 0f)
        {
            if (Time.time < st.next) return;
            st.time = 0f;
            var b = col ? col.bounds : new Bounds(transform.position, Vector3.one);
            // a random spot on or just outside the enemy's body
            st.offset = new Vector3(Random.Range(b.min.x - 0.2f, b.max.x + 0.2f),
                                    Random.Range(b.min.y, b.max.y + 0.4f)) - transform.position;
            st.r.enabled = true;
        }
        st.r.transform.position = Snap(transform.position + st.offset);

        st.time += Time.deltaTime;
        int n = sparkleFrames.Length;
        int step = (int)(st.time * sparkleFps);
        if (step >= n * 2 - 1)
        {
            st.r.enabled = false;
            st.time = -1f;
            st.next = Time.time + Random.Range(sparkleDelay.x, sparkleDelay.y);
            return;
        }
        st.r.sprite = sparkleFrames[step < n ? step : n * 2 - 2 - step];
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
