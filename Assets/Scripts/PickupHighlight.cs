using UnityEngine;

/// Makes a special pickup stand out: it bobs gently, a soft outline glow pulses behind it,
/// and a little star twinkles around it now and then. All movement is snapped to whole pixels.
public class PickupHighlight : MonoBehaviour
{
    [Header("Bob")]
    [Tooltip("How far it floats up and down, in units (0.125 = 2 pixels).")]
    public float bobHeight = 0.125f;
    public float bobPeriod = 1.6f;

    [Header("Glow")]
    public SpriteRenderer glow;
    [Range(0f, 1f)] public float glowMin = 0.2f;
    [Range(0f, 1f)] public float glowMax = 0.75f;
    public float glowPeriod = 1.2f;

    [Header("Twinkle")]
    public SpriteRenderer sparkle;
    public Sprite[] sparkleFrames;
    public float sparkleFps = 14f;
    [Tooltip("Random pause between twinkles, in seconds (min, max).")]
    public Vector2 sparkleDelay = new Vector2(0.6f, 1.5f);
    [Tooltip("Twinkles appear at a random spot within this distance of the centre.")]
    public float sparkleRadius = 0.6f;

    [Header("Blink")]
    [Tooltip("Seconds between blinks (0 = no blinking). Each blink hides the item briefly Blink Count times.")]
    public float blinkEvery = 0f;
    public int blinkCount = 2;
    public float blinkTime = 0.07f;

    public float pixelsPerUnit = 16f;

    SpriteRenderer icon;
    Vector3 start;
    float phase;
    float nextSparkle;
    float sparkleTime = -1f;

    void Start()
    {
        icon = GetComponent<SpriteRenderer>();
        start = transform.position;
        phase = Random.value * 10f;   // so items next to each other don't move in sync
        if (sparkle) sparkle.enabled = false;
        nextSparkle = Time.time + Random.Range(sparkleDelay.x, sparkleDelay.y);
    }

    void Update()
    {
        float t = Time.time + phase;

        // Bob
        var p = start;
        p.y += Mathf.Sin(t * 2f * Mathf.PI / bobPeriod) * bobHeight;
        transform.position = Snap(p);

        // Glow pulse
        if (glow)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / glowPeriod);
            var c = glow.color;
            c.a = Mathf.Lerp(glowMin, glowMax, k);
            glow.color = c;
        }

        // Blink: the item flashes off and on (blink-blink), the glow stays so it never fully disappears
        if (icon && blinkEvery > 0f)
        {
            float b = (Time.time + phase) % blinkEvery;
            int slot = (int)(b / blinkTime);
            icon.enabled = !(slot < blinkCount * 2 && slot % 2 == 0);
        }

        // Twinkle: frames play forward then back (0 1 2 3 2 1 0), then wait
        if (!sparkle || sparkleFrames == null || sparkleFrames.Length == 0) return;
        if (sparkleTime < 0f)
        {
            if (Time.time < nextSparkle) return;
            sparkleTime = 0f;
            var offset = Random.insideUnitCircle * sparkleRadius;
            sparkle.transform.position = Snap(transform.position + (Vector3)offset);
            sparkle.enabled = true;
        }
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

    Vector3 Snap(Vector3 v)
    {
        if (pixelsPerUnit <= 0f) return v;
        v.x = Mathf.Round(v.x * pixelsPerUnit) / pixelsPerUnit;
        v.y = Mathf.Round(v.y * pixelsPerUnit) / pixelsPerUnit;
        return v;
    }
}
