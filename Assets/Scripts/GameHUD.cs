using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// On-screen HUD: a blood bar (health) and a power bar (filled by cherries, spent on the Shift boost),
/// then counters for gems and, in story chapters, puzzle pieces (x/4).
/// Finding the last piece shows a check mark on the counter and a short "Congratulations!" ribbon.
/// Builds its own Canvas at runtime.
public class GameHUD : MonoBehaviour
{
    internal const float ReferenceHeight = 720f;
    internal const float CounterPitch = 144f;   // counter width (132) + gap
    internal const float SideInset = 24f;
    internal const float TopInset = 20f;
    internal const float IconSize = 48f;

    [Tooltip("No longer shown (the blood bar replaced the hearts counter); kept so scene references stay valid.")]
    public Sprite livesIcon;
    public Sprite cherryIcon;
    public Sprite gemIcon;
    [SerializeField] private Font uiFont;

    // Bars: the kit frame is 144x24 px with a 132x12 fill, drawn at 1.5x.
    const float BarScale = 1.5f;
    const float BarIconWidth = 40f;
    const float BarRowPitch = 42f;
    const float BlockGap = 30f;
    static readonly float BarWidth = 144f * BarScale;
    static readonly float BarHeight = 24f * BarScale;
    static readonly float BarInset = 6f * BarScale;

    // 2 Players: Foxy's portrait in a small wood window left of the bars (the bars, counters and boost hint move right).
    internal const float AvatarSize = 72f;   // kit window at 2 units per kit pixel (12-unit border); 16 px head at 3 units per pixel
    internal const float AvatarGap = 8f;
    float barsLeft = SideInset;

    Text gemText, pieceText;
    Image bloodFill, bloodTrail, powerFill;
    float shownBlood = -1f, trailBlood = -1f, trailHold;
    Image pieceCheck;
    RectTransform banner;
    Coroutine bannerRoutine;
    int shownPieces = -1;

    void Awake()
    {
        var canvasGo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, ReferenceHeight);
        scaler.matchWidthOrHeight = 1f;

        // Same bitmap font in every mode (the Endless scene has no font set on its HUD).
        var font = uiFont ? uiFont : Resources.Load<Font>("ShopUI/Monogram Bitmap");
        // The 2 Players match is made after the scene's Awake calls, so check its own condition here.
        if (TwoPlayerSettings.Enabled && FindAnyObjectByType<StoryChapterFinish>() != null)
        {
            Avatar(canvasGo.transform, new Vector2(0f, 1f), new Vector2(SideInset, -TopInset - (BarRowPitch + BarHeight) * 0.5f),
                "window_wood", "Characters/avatar_foxy", "Foxy Avatar");
            barsLeft = SideInset + AvatarSize + AvatarGap;
        }
        var bars = new GameObject("Bars", typeof(RectTransform)).GetComponent<RectTransform>();
        bars.SetParent(canvasGo.transform, false);
        bars.anchorMin = bars.anchorMax = bars.pivot = new Vector2(0f, 1f);
        bars.anchoredPosition = new Vector2(barsLeft, -TopInset);
        bars.sizeDelta = new Vector2(BarIconWidth + BarWidth, BarRowPitch + BarHeight);
        bloodFill = Bar(bars, "Blood", Resources.Load<Sprite>("ShopUI/icon_heart"), "ShopUI/bar_hp_full", 0, out bloodTrail);
        powerFill = Bar(bars, "Power", cherryIcon, "ShopUI/bar_xp_full", 1, out _);
        BoostHint(bars, font);

        float countersX = barsLeft + BarIconWidth + BarWidth + BlockGap;
        gemText = Counter(canvasGo.transform, gemIcon, countersX, "Gems", font, "berry", new Color32(90, 28, 56, 255));

        // Story chapters only (they end at a StoryChapterFinish); Endless has no puzzle pieces.
        if (FindAnyObjectByType<StoryChapterFinish>() != null)
            BuildPieceCounter(canvasGo.transform, font);
    }

    void BuildPieceCounter(Transform canvas, Font font)
    {
        float x = barsLeft + BarIconWidth + BarWidth + BlockGap + CounterPitch;
        pieceText = Counter(canvas, Resources.Load<Sprite>("ShopUI/item_puzzle"), x, "Pieces", font, "mint",
            new Color32(31, 74, 53, 255));

        var icon = (RectTransform)pieceText.transform.parent.Find("Icon");
        pieceCheck = new GameObject("Check", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        pieceCheck.rectTransform.SetParent(icon, false);
        pieceCheck.rectTransform.anchorMin = pieceCheck.rectTransform.anchorMax = new Vector2(1f, 0f);
        pieceCheck.rectTransform.anchoredPosition = new Vector2(-4f, 6f);
        pieceCheck.rectTransform.sizeDelta = new Vector2(30f, 27f);
        pieceCheck.sprite = Resources.Load<Sprite>("ShopUI/icon_check");
        pieceCheck.preserveAspect = true;
        pieceCheck.raycastTarget = false;
        pieceCheck.gameObject.SetActive(false);

        banner = new GameObject("Pieces Complete Banner", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        banner.SetParent(canvas, false);
        banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 1f);
        banner.anchoredPosition = new Vector2(0f, -TopInset - 70f);
        banner.sizeDelta = new Vector2(420f, 90f);
        var ribbon = banner.GetComponent<Image>();
        ribbon.sprite = Resources.Load<Sprite>("ShopUI/ribbon_cream");
        ribbon.type = Image.Type.Sliced;
        ribbon.raycastTarget = false;

        var message = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        message.rectTransform.SetParent(banner, false);
        message.rectTransform.anchorMin = Vector2.zero;
        message.rectTransform.anchorMax = Vector2.one;
        message.rectTransform.offsetMin = new Vector2(30f, 8f);
        message.rectTransform.offsetMax = new Vector2(-30f, -8f);
        message.font = font;
        message.fontSize = 48;
        message.alignment = TextAnchor.MiddleCenter;
        message.color = new Color32(92, 58, 38, 255);
        message.text = "Congratulations!";
        message.raycastTarget = false;
        message.gameObject.AddComponent<BitmapTextPixelScale>();
        banner.gameObject.SetActive(false);
    }

    /// A character portrait: a small kit window (window_wood / window_mint, sliced at 2 units per kit pixel like
    /// the bars) with the 16 px head inside at 3 units per pixel. `anchor` is the corner it hangs from; `position` its outer edge, vertically its centre.
    internal static Image Avatar(Transform parent, Vector2 anchor, Vector2 position, string slot, string head, string name)
    {
        var frame = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = frame.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(anchor.x, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = new Vector2(AvatarSize, AvatarSize);
        frame.sprite = Resources.Load<Sprite>("ShopUI/" + slot);
        frame.type = Image.Type.Sliced;
        frame.pixelsPerUnitMultiplier = 1.5f;   // the 48 px kit edition: 3 px per kit pixel -> 2 canvas units
        frame.raycastTarget = false;

        var face = new GameObject("Head", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        face.rectTransform.SetParent(rt, false);
        face.rectTransform.anchorMin = face.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        face.rectTransform.sizeDelta = new Vector2(48f, 48f);
        face.sprite = Resources.Load<Sprite>(head);
        face.preserveAspect = true;
        face.raycastTarget = false;
        face.enabled = face.sprite != null;
        return frame;
    }

    void OnEnable() { GameSession.Changed += Refresh; Refresh(); }
    void OnDisable() { GameSession.Changed -= Refresh; }

    /// One bar row: icon on the left, kit frame, and a horizontally filled bar inside it.
    /// `trail` is a pale copy behind the fill that lags behind, so a hit shows how much blood it took.
    static Image Bar(RectTransform parent, string name, Sprite icon, string fillSprite, int row, out Image trail)
    {
        float y = -row * BarRowPitch - BarHeight * 0.5f;

        var iconImage = new GameObject(name + " Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        iconImage.rectTransform.SetParent(parent, false);
        iconImage.rectTransform.anchorMin = iconImage.rectTransform.anchorMax = new Vector2(0f, 1f);
        iconImage.rectTransform.anchoredPosition = new Vector2(BarIconWidth * 0.4f, y);
        iconImage.rectTransform.sizeDelta = new Vector2(32f, 32f);
        iconImage.sprite = icon;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        iconImage.enabled = icon != null;

        var frame = new GameObject(name + " Bar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        frame.rectTransform.SetParent(parent, false);
        frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = new Vector2(0f, 1f);
        frame.rectTransform.pivot = new Vector2(0f, 0.5f);
        frame.rectTransform.anchoredPosition = new Vector2(BarIconWidth, y);
        frame.rectTransform.sizeDelta = new Vector2(BarWidth, BarHeight);
        frame.sprite = Resources.Load<Sprite>("ShopUI/bar_frame_cream");
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = false;

        var sprite = Resources.Load<Sprite>(fillSprite);
        trail = FillImage(frame.rectTransform, name + " Trail", sprite, new Color(1f, 1f, 1f, 0.55f));
        return FillImage(frame.rectTransform, name + " Fill", sprite, Color.white);
    }

    /// "Shift: boost" under the power bar, so players know how to spend it.
    static void BoostHint(RectTransform bars, Font font)
    {
        var hint = new GameObject("Boost Hint", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        hint.rectTransform.SetParent(bars, false);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = new Vector2(0f, 1f);
        hint.rectTransform.anchoredPosition = new Vector2(BarIconWidth + 4f, -(BarRowPitch + BarHeight) - 12f);   // a clear gap under the power bar
        hint.rectTransform.sizeDelta = new Vector2(BarWidth, 28f);
        hint.font = font;
        hint.fontSize = 32;
        hint.alignment = TextAnchor.MiddleLeft;
        hint.color = new Color32(42, 106, 76, 255);
        hint.text = "Shift: boost";
        hint.alignByGeometry = true;   // centred on the letters (the bitmap font has no ascent)
        hint.raycastTarget = false;
        // No outline: an outline doubles every stroke of the bitmap font and makes it look blurred.
        // The kit's mint textfield behind it, with matching dark ink, keeps it readable over the level instead.
        hint.gameObject.AddComponent<BitmapTextPixelScale>();
        var backing = new GameObject("Backing", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        backing.rectTransform.SetParent(bars, false);
        backing.rectTransform.SetSiblingIndex(hint.transform.GetSiblingIndex());
        backing.rectTransform.anchorMin = backing.rectTransform.anchorMax = backing.rectTransform.pivot = new Vector2(0f, 1f);
        backing.rectTransform.anchoredPosition = hint.rectTransform.anchoredPosition + new Vector2(-6f, 2f);
        backing.rectTransform.sizeDelta = new Vector2(158f, 32f);   // 12 glyphs x 12 units + padding
        backing.sprite = Resources.Load<Sprite>("ShopUI/textfield_mint");
        backing.type = Image.Type.Sliced;
        backing.pixelsPerUnitMultiplier = 1.5f;   // 2 canvas units per kit pixel, like the other HUD frames
        backing.raycastTarget = false;
    }

    static Image FillImage(RectTransform frame, string name, Sprite sprite, Color color)
    {
        var fill = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        fill.rectTransform.SetParent(frame, false);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = new Vector2(BarInset, BarInset);
        fill.rectTransform.offsetMax = new Vector2(-BarInset, -BarInset);
        fill.sprite = sprite;
        fill.color = color;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.raycastTarget = false;
        return fill;
    }

    void LateUpdate()
    {
        if (bloodFill == null) return;

        // Blood: the bar drops quickly; the pale trail waits a moment, then drains to match.
        float blood = GameSession.MaxBlood > 0 ? (float)GameSession.Blood / GameSession.MaxBlood : 0f;
        if (shownBlood < 0f) shownBlood = trailBlood = blood;
        float dt = Time.unscaledDeltaTime;
        shownBlood = Mathf.MoveTowards(shownBlood, blood, dt * 2.5f);
        if (blood > trailBlood) { trailBlood = blood; trailHold = 0f; }
        else if (blood < trailBlood)
        {
            trailHold += dt;
            if (trailHold > 0.4f) trailBlood = Mathf.MoveTowards(trailBlood, blood, dt * 0.8f);
        }
        else trailHold = 0f;
        bloodFill.fillAmount = shownBlood;
        bloodTrail.fillAmount = trailBlood;

        powerFill.fillAmount = GameSession.Power / GameSession.MaxPower;
        bloodTrail.enabled = trailBlood > shownBlood + 0.001f;
    }

    void Refresh()
    {
        if (gemText == null) return;
        gemText.text = GameSession.Gems.ToString();
        RefreshPieces();
    }

    void RefreshPieces()
    {
        if (pieceText == null) return;
        int pieces = Mathf.Min(GameSession.PuzzlePieces, GameSession.PiecesPerLevel);
        bool complete = pieces >= GameSession.PiecesPerLevel;
        pieceText.text = pieces + "/" + GameSession.PiecesPerLevel;
        pieceCheck.gameObject.SetActive(complete);

        // Celebrate only when the last piece is picked up now, not when the HUD first shows a finished count.
        if (complete && shownPieces >= 0 && shownPieces < GameSession.PiecesPerLevel)
        {
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = StartCoroutine(ShowBanner());
        }
        shownPieces = pieces;
    }

    IEnumerator ShowBanner()
    {
        banner.gameObject.SetActive(true);
        for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
        {
            float s = Mathf.SmoothStep(0.6f, 1f, t / 0.25f) + Mathf.Sin(t / 0.25f * Mathf.PI) * 0.08f;
            banner.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        banner.localScale = Vector3.one;
        yield return new WaitForSecondsRealtime(2.5f);
        banner.gameObject.SetActive(false);
        bannerRoutine = null;
    }

    /// A kit counter: the counter frame in this colour (counter_frame_<color>, the kit's counter with its icon and
    /// digits removed), the icon on the left and the number in the frame's own dark ink.
    static Text Counter(Transform parent, Sprite icon, float x, string name, Font font, string color, Color ink)
    {
        var frame = new GameObject(name + " Counter", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = frame.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -TopInset);
        rt.sizeDelta = new Vector2(132f, 40f);
        frame.sprite = Resources.Load<Sprite>("ShopUI/counter_frame_" + color);
        frame.type = Image.Type.Sliced;
        frame.pixelsPerUnitMultiplier = 1.5f;   // 2 canvas units per kit pixel, like the bars
        frame.raycastTarget = false;

        var img = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(rt, false);
        img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = new Vector2(0f, 0.5f);
        img.rectTransform.anchoredPosition = new Vector2(8f, 0f);
        img.rectTransform.sizeDelta = new Vector2(28f, 28f);
        img.sprite = icon;
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.enabled = icon != null;

        var txt = new GameObject("Count", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        txt.rectTransform.SetParent(rt, false);
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = new Vector2(44f, 4f);
        txt.rectTransform.offsetMax = new Vector2(-8f, -4f);
        txt.font = font;
        txt.fontSize = 48;
        txt.alignment = TextAnchor.MiddleLeft;
        txt.alignByGeometry = true;   // centred on the digits (the bitmap font has no ascent)
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.color = ink;
        txt.raycastTarget = false;
        txt.gameObject.AddComponent<BitmapTextPixelScale>();
        return txt;
    }
}
