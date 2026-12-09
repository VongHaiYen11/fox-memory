using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// Helper, the moon, talking to Foxy: a wood window along the bottom of the screen with the moon in a wood slot
/// on the left, a "Helper" nametag on the window's top-left edge, the line typed out, and a blinking ">" when
/// the line is complete. Enter / Space / Right arrow / a click shows the whole line, then goes to the next one.
/// "[gem]" in a line is drawn as the gem icon. The game is paused while it is open.
public sealed class HelperDialog : MonoBehaviour
{
    public const string HelperName = "Helper";

    const string Art = "ShopUI/";
    const float Texel = 4f;                    // canvas units per kit pixel (1080p canvas)
    const float PpuMultiplier = 3f / Texel;    // kit sprites are the 48 px edition (3 px per kit pixel)
    const float TypeSpeed = 42f;               // characters per second
    const float InputDelay = 0.25f;            // ignore the key that led here
    const char GemToken = '\u0001';
    static readonly Color Ink = new Color32(66, 38, 34, 255);

    static HelperDialog current;
    public static bool IsOpen => current != null;

    readonly List<string> lines = new List<string>();
    Action onDone;
    int index = -1;
    string line;
    int gemIndex = -1, shownCount = -1;
    float lineStarted, openedAt, previousTimeScale;
    bool fullyShown, clicked, finished;
    Font font;
    Text text;
    InlineIconMarker marker;
    Image gem, next;

    /// Shows the lines one after another, then calls onDone (with the game unpaused again).
    public static void Show(IList<string> say, Action onDone = null)
    {
        if (current != null) return;
        if (say == null || say.Count == 0) { onDone?.Invoke(); return; }
        current = new GameObject("Helper Dialog").AddComponent<HelperDialog>();
        current.Open(say, onDone);
    }

    public static void Show(string say, Action onDone = null) => Show(new[] { say }, onDone);

    void Open(IList<string> say, Action done)
    {
        lines.AddRange(say);
        onDone = done;
        Build();
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        openedAt = Time.unscaledTime;
        EventSystem.current?.SetSelectedGameObject(null);   // Enter must not press a button underneath
        NextLine();
    }

    void NextLine()
    {
        index++;
        if (index >= lines.Count) { Finish(); return; }
        line = lines[index].Replace("[gem]", GemToken.ToString());
        gemIndex = line.IndexOf(GemToken);
        lineStarted = Time.unscaledTime;
        fullyShown = false;
        shownCount = -1;
        gem.enabled = false;
    }

    void Advance()
    {
        if (!fullyShown) fullyShown = true;
        else NextLine();
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        if (current == this) current = null;
        Time.timeScale = previousTimeScale;
        Destroy(gameObject);
        onDone?.Invoke();
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (!finished) Time.timeScale = previousTimeScale;   // the scene was unloaded under it
    }

    void Update()
    {
        if (finished) return;
        var kb = Keyboard.current;
        bool pressed = clicked || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                                                  kb.spaceKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame));
        clicked = false;
        if (pressed && Time.unscaledTime - openedAt >= InputDelay)
        {
            Advance();
            if (finished) return;
        }

        int count = fullyShown ? line.Length
            : Mathf.Min(line.Length, Mathf.FloorToInt((Time.unscaledTime - lineStarted) * TypeSpeed));
        if (count >= line.Length) fullyShown = true;
        if (count != shownCount)
        {
            shownCount = count;
            // Typed out, the rest kept invisible so the line wraps the same way from the first letter.
            string shown = line.Substring(0, count), hidden = line.Substring(count);
            text.text = Mark(shown) + (hidden.Length > 0 ? "<color=#00000000>" + Mark(hidden) + "</color>" : "");
        }

        var tint = Ink;
        tint.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
        next.color = tint;
        next.enabled = fullyShown;
    }

    void LateUpdate()
    {
        if (finished) return;
        // The gem sits on the invisible placeholder in the text once the typing has reached it.
        bool showGem = gemIndex >= 0 && shownCount > gemIndex && marker.Found;
        gem.enabled = showGem;
        if (showGem) gem.rectTransform.localPosition = marker.Center;
    }

    static string Mark(string s) => s.Replace(GemToken.ToString(), InlineIconMarker.MarkerTag);

    // ------------------------------------------------------------------ build
    void Build()
    {
        font = Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 345;   // above the chapter dialogs and the controls guide
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        gameObject.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
        {
            var events = new GameObject("Helper Event System");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();
        }
        var root = (RectTransform)transform;

        // A light dim that also takes the clicks.
        var dim = NewImage(root, "Dim", null, Vector2.zero, Vector2.zero);
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.color = new Color(0.054f, 0.035f, 0.043f, 0.35f);
        dim.raycastTarget = true;
        var click = dim.gameObject.AddComponent<Button>();
        click.transition = Selectable.Transition.None;
        click.navigation = new Navigation { mode = Navigation.Mode.None };
        click.onClick.AddListener(() => clicked = true);

        // Wood window along the bottom.
        var window = NewImage(root, "Window", Load("window_wood"), new Vector2(0f, 40f), new Vector2(1560f, 300f));
        Anchor(window.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
        Slice(window);
        var w = window.rectTransform;

        // Moon avatar in a wood slot.
        var slot = NewImage(w, "Avatar", Load("slot_wood_normal"), new Vector2(40f, 0f), new Vector2(220f, 220f));
        Anchor(slot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
        Slice(slot);
        var moon = NewImage(slot.rectTransform, "Moon", Load("icon_moon"), Vector2.zero, new Vector2(30f * 4f, 27f * 4f));
        Anchor(moon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        moon.preserveAspect = true;

        // "Helper" nametag on the window's top-left edge.
        var tag = NewImage(w, "Nametag", Load("nametag_wood"), new Vector2(40f, 0f), new Vector2(220f, 64f));
        Anchor(tag.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f));
        Slice(tag);
        var nameLabel = NewText(tag.rectTransform, "Name", 48, TextAnchor.MiddleCenter);
        Stretch(nameLabel.rectTransform, new Vector2(8f, 0f), new Vector2(-8f, 0f));
        nameLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        nameLabel.alignByGeometry = true;   // centred on the letters (the bitmap font has no ascent)
        nameLabel.text = HelperName;

        // The line, right of the avatar.
        text = NewText(w, "Line", 48, TextAnchor.UpperLeft);
        Stretch(text.rectTransform, new Vector2(300f, 44f), new Vector2(-100f, -52f));
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = true;
        text.GetComponent<BitmapTextPixelScale>().SetWrapAtPixelSize(true);
        marker = text.gameObject.AddComponent<InlineIconMarker>();   // after the pixel scaling: sees final positions

        gem = NewImage(text.rectTransform, "Gem", Load("icon_gem"), Vector2.zero, new Vector2(15f * 2f, 13f * 2f));
        Anchor(gem.rectTransform, text.rectTransform.pivot, new Vector2(0.5f, 0.5f));
        gem.enabled = false;

        // Blinking ">" at the bottom right.
        next = NewImage(w, "Next", Load("icon_play"), new Vector2(-44f, 36f), new Vector2(8f * Texel, 9f * Texel));
        Anchor(next.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f));
        next.raycastTarget = true;
        var nextButton = next.gameObject.AddComponent<Button>();
        nextButton.transition = Selectable.Transition.None;
        nextButton.navigation = new Navigation { mode = Navigation.Mode.None };
        nextButton.onClick.AddListener(() => clicked = true);
        next.enabled = false;
    }

    static Sprite Load(string name) => Resources.Load<Sprite>(Art + name);

    static void Slice(Image image)
    {
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = PpuMultiplier;
    }

    static void Anchor(RectTransform rect, Vector2 anchor, Vector2 pivot)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
    }

    static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    static Image NewImage(RectTransform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(parent, false);
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    Text NewText(RectTransform parent, string name, int size, TextAnchor alignment)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.rectTransform.SetParent(parent, false);
        label.font = font;
        label.fontSize = size;
        label.alignment = alignment;
        label.color = Ink;
        label.raycastTarget = false;
        label.supportRichText = false;
        label.gameObject.AddComponent<BitmapTextPixelScale>();
        return label;
    }
}
