using UnityEngine;
using UnityEngine.UI;

/// On-screen counters: hearts (Foxy icon), cherries and gems. Builds its own Canvas at runtime.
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

    Text livesText, cherryText, gemText;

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
    }

    void OnEnable() { GameSession.Changed += Refresh; Refresh(); }
    void OnDisable() { GameSession.Changed -= Refresh; }

    void Refresh()
    {
        if (livesText == null) return;
        livesText.text = "x " + GameSession.Hearts;
        cherryText.text = "x " + GameSession.Cherries;
        gemText.text = "x " + GameSession.Gems;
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
