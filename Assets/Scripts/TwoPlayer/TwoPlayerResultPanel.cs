using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// End of a two-player round: "Foxy wins!" or "Villain wins!", with Replay (the same chapter again) and Menu.
public sealed class TwoPlayerResultPanel : MonoBehaviour
{
    const string Art = "ShopUI/";
    static readonly Color Ink = new Color32(43, 28, 25, 255);

    public static void Show(bool foxyWon)
    {
        AutoRunToggle.EnsureEventSystem();
        var go = new GameObject("Two Player Result", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.AddComponent<TwoPlayerResultPanel>().Build(foxyWon);
    }

    void Build(bool foxyWon)
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 1f;
        var font = Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var dim = NewRect("Dim", transform, Vector2.zero, Vector2.one, Vector2.zero);
        dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        var window = NewRect("Window", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(640f, 340f));
        var frame = window.gameObject.AddComponent<Image>();
        frame.sprite = Resources.Load<Sprite>(Art + "window_cream");
        frame.type = Image.Type.Sliced;

        var title = NewText(window, font, foxyWon ? "Foxy wins!" : TwoPlayerHud.VillainName + " wins!", 64,
            foxyWon ? new Color32(214, 110, 20, 255) : new Color32(91, 42, 134, 255));
        title.rectTransform.anchorMin = new Vector2(0f, 0.6f);
        title.rectTransform.anchorMax = new Vector2(1f, 0.92f);

        var sub = NewText(window, font, foxyWon ? "The challenge is solved." : "Foxy didn't make it.", 32, Ink);
        sub.rectTransform.anchorMin = new Vector2(0f, 0.42f);
        sub.rectTransform.anchorMax = new Vector2(1f, 0.6f);

        // Replay reloads the chapter Foxy is in (by its own scene, not whichever scene happens to be active).
        var foxy = FindAnyObjectByType<FoxyController>();
        var chapter = foxy ? foxy.gameObject.scene : SceneManager.GetActiveScene();
        string chapterPath = chapter.path;
        var replay = NewButton(window, font, "Replay", new Vector2(0.27f, 0.2f), () => Load(chapterPath));
        var menu = NewButton(window, font, "Menu", new Vector2(0.73f, 0.2f), () => Load("Assets/Scenes/MainMenu.unity"));
        ButtonKey.Confirm(replay);
        ButtonKey.Back(menu);
        EventSystem.current?.SetSelectedGameObject(replay.gameObject);
    }

    static void Load(string scenePath)
    {
        int buildIndex = SceneUtility.GetBuildIndexByScenePath(scenePath);
        Debug.Log($"[TwoPlayer] Result button: loading '{scenePath}' (build index {buildIndex}).");
        if (buildIndex < 0) return;
        Time.timeScale = 1f;
        SceneManager.LoadScene(buildIndex);
    }

    static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.sizeDelta = size;
        return rt;
    }

    static Text NewText(RectTransform parent, Font font, string value, int size, Color color)
    {
        var rt = NewRect("Text", parent, Vector2.zero, Vector2.one, Vector2.zero);
        var text = rt.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        // Centre on the letters themselves: the bitmap font has no ascent, so plain middle alignment draws the
        // text above the middle of its box (and above icons / keys beside it).
        text.alignByGeometry = true;
        // Sizes are multiples of the font's 16 px and snapped to whole screen pixels; otherwise the edges of
        // neighbouring glyphs in the font atlas bleed in as thin lines.
        text.gameObject.AddComponent<BitmapTextPixelScale>();
        return text;
    }

    static Button NewButton(RectTransform parent, Font font, string label, Vector2 anchor, UnityEngine.Events.UnityAction onClick)
    {
        var rt = NewRect(label, parent, anchor, anchor, new Vector2(240f, 76f));
        var image = rt.gameObject.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>(Art + "button_cream_normal");
        image.type = Image.Type.Sliced;
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Resources.Load<Sprite>(Art + "button_cream_hover"),
            selectedSprite = Resources.Load<Sprite>(Art + "button_cream_hover"),
            pressedSprite = Resources.Load<Sprite>(Art + "button_cream_pressed")
        };
        button.onClick.AddListener(onClick);
        NewText(rt, font, label, 48, Ink);
        return button;
    }
}
