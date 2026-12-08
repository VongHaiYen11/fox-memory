using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// The Endless run's sense of place and progress (ChunkSpawner adds it):
///   - light ambient particles per zone: petals in Sunny Land, fireflies in the Forest, drifting seeds in the Field;
///   - a golden flag standing in the world at the player's best distance, and a "New record!" ribbon on passing it.
/// (No zone-name ribbon on entering a zone: the user found it ugly.)
[DefaultExecutionOrder(210)]   // after the camera and the backgrounds have moved this frame
public class EndlessFlair : MonoBehaviour
{
    [Tooltip("Ambient particles per second in a zone.")]
    public float ambientRate = 1.6f;
    public float bannerTime = 1.8f;

    static readonly Color Ink = new Color32(92, 58, 38, 255);
    static readonly Color[] PetalColors = { new Color32(255, 190, 210, 230), new Color32(255, 238, 244, 220) };
    static readonly Color FireflyColor = new Color32(224, 255, 150, 255);
    static readonly Color SeedColor = new Color32(255, 236, 190, 215);
    static readonly Color Gold = new Color32(255, 214, 110, 255);

    ChunkSpawner spawner;
    Camera cam;
    EndlessZone? zone;
    float emitDebt;

    int best;
    Transform flag;
    SpriteRenderer flagRenderer;
    bool flagPlaced, recordCelebrated;
    readonly RaycastHit2D[] hits = new RaycastHit2D[8];

    RectTransform banner;
    CanvasGroup bannerGroup;
    Text bannerText;
    readonly Queue<string> bannerQueue = new Queue<string>();
    float bannerStart = -100f;

    void Awake()
    {
        spawner = GetComponent<ChunkSpawner>();
        if (!spawner) spawner = FindAnyObjectByType<ChunkSpawner>();
        if (!spawner) { enabled = false; return; }
        spawner.ZoneChanged += OnZoneChanged;
        best = EndlessRun.BestDistanceMeters;
        recordCelebrated = best <= 0;   // the first run has no record to beat
        BuildBanner();
    }

    void OnDestroy()
    {
        if (spawner) spawner.ZoneChanged -= OnZoneChanged;
    }

    void OnZoneChanged(ZoneDefinition z)
    {
        if (!z) return;
        zone = z.zone;
    }

    void LateUpdate()
    {
        if (!cam) cam = Camera.main;
        if (!cam) return;
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        Vector2 c = cam.transform.position;

        Ambient(c, halfW, halfH);
        BestFlag(c, halfW, halfH);
        AnimateBanner();
    }

    // ------------------------------------------------------------------ ambient particles
    void Ambient(Vector2 c, float halfW, float halfH)
    {
        if (zone == null || Time.timeScale <= 0f) return;
        emitDebt += ambientRate * Time.deltaTime;
        while (emitDebt >= 1f)
        {
            emitDebt -= 1f;
            // Mostly to the right of the view: the camera runs right, so they drift through it.
            float x = Random.Range(c.x - halfW * 0.4f, c.x + halfW + 6f);
            switch (zone.Value)
            {
                case EndlessZone.SunnyLand:
                    PixelParticles.Instance.Emit(new PixelParticles.Spec
                    {
                        sprite = PixelSprites.Petal, color = PetalColors[Random.Range(0, PetalColors.Length)],
                        life = 7f, sway = 0.35f, swayFreq = 0.35f, fadeIn = 0.6f, order = 15,
                    }, new Vector2(x, c.y + halfH + 0.5f), new Vector2(Random.Range(-1.3f, -0.5f), Random.Range(-1f, -0.6f)));
                    break;
                case EndlessZone.Forest:
                    PixelParticles.Instance.Emit(new PixelParticles.Spec
                    {
                        sprite = PixelSprites.Firefly, color = FireflyColor,
                        life = 5f, sway = 0.25f, swayFreq = 0.25f, twinkle = 0.75f, fadeIn = 0.8f, order = 15,
                    }, new Vector2(x, Random.Range(c.y - halfH * 0.7f, c.y + halfH * 0.5f)),
                       new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(-0.15f, 0.3f)));
                    break;
                case EndlessZone.Field:
                    PixelParticles.Instance.Emit(new PixelParticles.Spec
                    {
                        sprite = Random.value < 0.8f ? PixelSprites.Seed : PixelSprites.SmallSparkle,
                        color = Random.value < 0.8f ? SeedColor : Gold,
                        life = 7f, sway = 0.25f, swayFreq = 0.3f, fadeIn = 0.8f, order = 15,
                    }, new Vector2(x, Random.Range(c.y - halfH * 0.8f, c.y + halfH * 0.2f)),
                       new Vector2(Random.Range(0.2f, 0.7f), Random.Range(0.15f, 0.45f)));
                    break;
            }
        }
    }

    // ------------------------------------------------------------------ best-distance flag
    void BestFlag(Vector2 c, float halfW, float halfH)
    {
        if (best <= 0) return;
        float flagX = spawner.DistanceOriginX + best;

        if (!flagPlaced && c.x + halfW + 4f >= flagX)
        {
            flagPlaced = true;
            // On the ground at the record, or a little further on if the record is over a pit.
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Physics2D.DefaultRaycastLayers);
            for (float dx = 0f; dx <= 6f && !flag; dx += 0.5f)
            {
                int n = Physics2D.Raycast(new Vector2(flagX + dx, c.y + halfH + 6f), Vector2.down, filter, hits, halfH * 2f + 20f);
                for (int i = 0; i < n; i++)
                {
                    if (hits[i].rigidbody && hits[i].rigidbody.GetComponent<FoxyController>()) continue;
                    if (hits[i].collider.GetComponentInParent<EnemyBase>()) continue;
                    MakeFlag(new Vector2(flagX + dx, hits[i].point.y));
                    break;
                }
            }
        }
        if (flagRenderer) flagRenderer.sprite = PixelSprites.Flag((int)(Time.time * 6f) % 3);

        if (!recordCelebrated && spawner.DistanceMeters > best)
        {
            recordCelebrated = true;
            Vector2 at = flag ? (Vector2)flag.position + new Vector2(0.4f, 1.4f) : (Vector2)spawner.player.position + Vector2.up;
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                PixelParticles.Instance.Emit(new PixelParticles.Spec
                {
                    sprite = i % 3 == 0 ? PixelSprites.Sparkle : PixelSprites.SmallSparkle, color = Gold,
                    life = 0.9f, gravity = 2f, drag = 1.5f, order = 22,
                }, at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(2.5f, 4.5f));
            }
            GameAudio.Play(Sfx.PowerUp);
            ShowBanner("New record!");
        }
    }

    void MakeFlag(Vector2 foot)
    {
        flag = new GameObject("Best Distance Flag").transform;
        flag.SetParent(transform, false);
        flag.position = foot;
        flagRenderer = flag.gameObject.AddComponent<SpriteRenderer>();
        flagRenderer.sprite = PixelSprites.Flag(0);
        flagRenderer.sortingOrder = 18;   // behind Foxy (20), in front of the tiles
    }

    // ------------------------------------------------------------------ banner
    void BuildBanner()
    {
        var canvasGo = new GameObject("Endless Flair Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 101;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var ribbon = new GameObject("Banner", typeof(RectTransform), typeof(Image), typeof(CanvasGroup)).GetComponent<Image>();
        banner = ribbon.rectTransform;
        banner.SetParent(canvasGo.transform, false);
        banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 1f);
        banner.anchoredPosition = new Vector2(0f, -176f);
        banner.sizeDelta = new Vector2(380f, 84f);
        ribbon.sprite = Resources.Load<Sprite>("ShopUI/ribbon_cream");
        ribbon.type = Image.Type.Sliced;
        ribbon.raycastTarget = false;
        bannerGroup = ribbon.GetComponent<CanvasGroup>();
        bannerGroup.blocksRaycasts = false;

        bannerText = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        bannerText.rectTransform.SetParent(banner, false);
        bannerText.rectTransform.anchorMin = Vector2.zero;
        bannerText.rectTransform.anchorMax = Vector2.one;
        bannerText.rectTransform.offsetMin = new Vector2(30f, 8f);
        bannerText.rectTransform.offsetMax = new Vector2(-30f, -8f);
        bannerText.font = Resources.Load<Font>("ShopUI/Monogram Bitmap");
        bannerText.fontSize = 48;
        bannerText.alignment = TextAnchor.MiddleCenter;
        bannerText.alignByGeometry = true;
        bannerText.color = Ink;
        bannerText.raycastTarget = false;
        bannerText.gameObject.AddComponent<BitmapTextPixelScale>();
        banner.gameObject.SetActive(false);
    }

    void ShowBanner(string text)
    {
        if (!bannerQueue.Contains(text)) bannerQueue.Enqueue(text);
    }

    void AnimateBanner()
    {
        float t = Time.unscaledTime - bannerStart;
        const float inTime = 0.25f, outTime = 0.45f;
        float total = inTime + bannerTime + outTime;
        if (t >= total)
        {
            // Not over the Game Over panel.
            var run = spawner.GetComponent<EndlessRun>();
            if (bannerQueue.Count == 0 || (run && run.IsOver) || ControlsGuide.AnyOpen)
            {
                if (banner.gameObject.activeSelf) banner.gameObject.SetActive(false);
                if (run && run.IsOver) bannerQueue.Clear();
                return;
            }
            bannerText.text = bannerQueue.Dequeue();
            banner.sizeDelta = new Vector2(Mathf.Max(260f, 110f + 22f * bannerText.text.Length), banner.sizeDelta.y);
            bannerStart = Time.unscaledTime;
            t = 0f;
            banner.gameObject.SetActive(true);
        }
        float k = Mathf.Clamp01(t / inTime);
        float s = Mathf.SmoothStep(0.7f, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.06f;
        banner.localScale = new Vector3(s, s, 1f);
        bannerGroup.alpha = t < inTime ? k : t > inTime + bannerTime ? 1f - (t - inTime - bannerTime) / outTime : 1f;
    }
}
