using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// On-screen counters: hearts (Foxy icon), cherries, gems and, in story chapters, puzzle pieces (x/4).
/// Finding the last piece shows a check mark on the counter and a short "Congratulations!" ribbon.
/// Builds its own Canvas at runtime.
public class GameHUD : MonoBehaviour
{
    internal const float ReferenceHeight = 720f;
    internal const float CounterPitch = 150f;
    internal const float SideInset = 24f;
    internal const float TopInset = 20f;
    internal const float IconSize = 48f;

    public Sprite livesIcon;
    public Sprite cherryIcon;
    public Sprite gemIcon;
    [SerializeField] private Font uiFont;

    Text livesText, cherryText, gemText, pieceText;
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

        var font = uiFont;
        livesText = Counter(canvasGo.transform, livesIcon, 0, font);
        cherryText = Counter(canvasGo.transform, cherryIcon, 1, font);
        gemText = Counter(canvasGo.transform, gemIcon, 2, font);

        // Story chapters only (they end at a StoryChapterFinish); Endless has no puzzle pieces.
        if (FindAnyObjectByType<StoryChapterFinish>() != null)
            BuildPieceCounter(canvasGo.transform, font);
    }

    void BuildPieceCounter(Transform canvas, Font font)
    {
        pieceText = Counter(canvas, Resources.Load<Sprite>("ShopUI/item_puzzle"), 3, font);
        pieceText.rectTransform.sizeDelta = new Vector2(110f, 48f);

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

    void OnEnable() { GameSession.Changed += Refresh; Refresh(); }
    void OnDisable() { GameSession.Changed -= Refresh; }

    void Refresh()
    {
        if (livesText == null) return;
        livesText.text = "x " + GameSession.Hearts;
        cherryText.text = "x " + GameSession.Cherries;
        gemText.text = "x " + GameSession.Gems;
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

    static Text Counter(Transform parent, Sprite icon, int slot, Font font)
    {
        var row = new GameObject("Counter " + slot, typeof(RectTransform));
        var rt = (RectTransform)row.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(SideInset + slot * CounterPitch, -TopInset);
        rt.sizeDelta = new Vector2(140f, 48f);

        var img = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(rt, false);
        img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = new Vector2(0f, 0.5f);
        img.rectTransform.anchoredPosition = new Vector2(0f, slot == 0 ? 4f : 0f);
        img.rectTransform.sizeDelta = new Vector2(IconSize, IconSize);
        img.sprite = icon;
        img.preserveAspect = true;
        img.enabled = icon != null;

        var txt = new GameObject("Count", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        txt.rectTransform.SetParent(rt, false);
        txt.rectTransform.anchorMin = txt.rectTransform.anchorMax = txt.rectTransform.pivot = new Vector2(0f, 0.5f);
        txt.rectTransform.anchoredPosition = new Vector2(48f, -4f);
        txt.rectTransform.sizeDelta = new Vector2(90f, 48f);
        txt.font = font;
        txt.fontSize = 60;
        txt.alignment = TextAnchor.MiddleLeft;
        txt.color = Color.white;
        var outline = txt.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.17f, 0.11f, 0.22f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);
        txt.gameObject.AddComponent<BitmapTextPixelScale>();
        return txt;
    }
}
