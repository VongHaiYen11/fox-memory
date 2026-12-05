using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Settings window for the main menu, opened by its "Settings" button. Built at runtime from the Cozy Pixel
/// UI Kit's wood pieces: a titled wood window with a close button, a wood panel holding
///   Music    [slider]  70%
///   Sound    [slider]  45%
/// and Save / Back. Changes are heard at once; Save keeps them, Back / X / Esc puts the saved values back.
/// The slider is the kit's slider_wood cut into track, fill and knob (slider_*_wood in Resources/ShopUI).
public sealed class SettingsMenu : MonoBehaviour
{
    const string Art = "ShopUI/";
    const float Texel = 4f;                    // canvas units per kit pixel (1080p canvas)
    const float PpuMultiplier = 3f / Texel;    // kit sprites are the 48 px edition (3 px per kit pixel)
    static readonly Color Ink = new Color32(66, 38, 34, 255);
    static readonly Color HeaderInk = new Color32(255, 246, 221, 255);

    static bool bootstrapped;

    GameObject window;
    Font font;
    Slider musicSlider, soundSlider;
    Text musicValue, soundValue;
    float savedMusic, savedSound;
    GameObject previousSelection;

    // ------------------------------------------------------------------ bootstrap
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (bootstrapped) return;
        bootstrapped = true;
        SceneManager.sceneLoaded += (scene, mode) => Hook();
        Hook();
    }

    /// In the main menu (the scene with the mode picker), wire the existing "Settings" button to this window.
    static void Hook()
    {
        if (FindAnyObjectByType<GameModePicker>(FindObjectsInactive.Include) == null) return;
        if (FindAnyObjectByType<SettingsMenu>() != null) return;
        Button settings = null;
        foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (button.name == "Settings") { settings = button; break; }
        if (settings == null) return;

        var menu = new GameObject("Settings Menu").AddComponent<SettingsMenu>();
        settings.onClick.AddListener(menu.Open);
    }

    // ------------------------------------------------------------------ open / close
    public void Open()
    {
        if (window != null) return;
        savedMusic = GameAudio.MusicLevel;
        savedSound = GameAudio.SoundLevel;
        Build();
        previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        EventSystem.current?.SetSelectedGameObject(musicSlider.gameObject);   // arrows move the sliders
    }

    void Save()
    {
        GameAudio.SaveLevels();
        Close();
    }

    /// Back, X or Esc: forget the changes.
    void Back()
    {
        GameAudio.MusicLevel = savedMusic;
        GameAudio.SoundLevel = savedSound;
        Close();
    }

    void Close()
    {
        if (window == null) return;
        Destroy(window);
        window = null;
        if (previousSelection && EventSystem.current) EventSystem.current.SetSelectedGameObject(previousSelection);
    }

    void Update()
    {
        if (window == null) return;
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Back();
    }

    // ------------------------------------------------------------------ build
    void Build()
    {
        font = Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        window = new GameObject("Settings Window", typeof(RectTransform));
        window.transform.SetParent(transform, false);
        var canvas = window.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = window.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        window.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
        {
            var events = new GameObject("Settings Event System");
            events.transform.SetParent(transform, false);
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();
        }

        var root = (RectTransform)window.transform;
        var dim = NewImage(root, "Dim", null, Vector2.zero, Vector2.zero, Vector2.zero);
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.color = new Color(0.054f, 0.035f, 0.043f, 0.72f);
        dim.raycastTarget = true;

        // Titled wood window: the header band is the top 17 kit pixels.
        var frame = NewImage(root, "Window", Load("window_titled_wood"), new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(1080f, 592f));
        Slice(frame);
        var w = frame.rectTransform;
        var title = Label(w, "Title", "Settings", 48, TextAnchor.MiddleCenter, HeaderInk);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10.5f * Texel), new Vector2(600f, 44f));

        var close = IconButton(w, "Close", "btn_close_wood", new Vector2(1f, 1f), new Vector2(-24f - 30f, -10.5f * Texel),
            new Vector2(18f * 3f, 18f * 3f));
        close.onClick.AddListener(Back);

        // Wood panel with the two rows
        var panel = NewImage(w, "Panel", Load("panel_wood"), Vector2.zero, Vector2.zero, Vector2.zero);
        Slice(panel);
        var p = panel.rectTransform;
        p.anchorMin = Vector2.zero;
        p.anchorMax = Vector2.one;
        p.offsetMin = new Vector2(40f, 130f);
        p.offsetMax = new Vector2(-40f, -96f);

        musicSlider = SliderRow(p, 0, "icon_music", new Vector2(10f, 10f), "Music", GameAudio.MusicLevel, out musicValue,
            v => GameAudio.MusicLevel = v);
        soundSlider = SliderRow(p, 1, "icon_sound", new Vector2(11f, 9f), "Sound", GameAudio.SoundLevel, out soundValue,
            v => GameAudio.SoundLevel = v);

        // Save / Back
        var save = TextButton(w, "Save", new Vector2(-170f, 66f));
        save.onClick.AddListener(Save);
        var back = TextButton(w, "Back", new Vector2(170f, 66f));
        back.onClick.AddListener(Back);
    }

    const float RowTop = 100f, RowPitch = 128f;
    const float IconX = 64f, LabelX = 112f, ControlX = 430f, ControlWidth = 380f, ValueRight = 40f;

    float RowY(int row) => -RowTop - row * RowPitch;

    void RowLabel(RectTransform panel, int row, string icon, Vector2 iconPixels, string text)
    {
        var image = NewImage(panel, text + " Icon", Load(icon), new Vector2(0f, 1f), new Vector2(IconX, RowY(row)),
            iconPixels * Texel);
        image.preserveAspect = true;
        var label = Label(panel, text, text, 64, TextAnchor.MiddleLeft, Ink);
        Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(LabelX, RowY(row)), new Vector2(300f, 64f), new Vector2(0f, 0.5f));
    }

    Slider SliderRow(RectTransform panel, int row, string icon, Vector2 iconPixels, string text, float level,
        out Text valueLabel, System.Action<float> apply)
    {
        RowLabel(panel, row, icon, iconPixels, text);

        // Slider: track (empty), fill and knob, all from the kit's slider_wood.
        var root = new GameObject(text + " Slider", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(panel, false);
        Place(root, new Vector2(0f, 1f), new Vector2(ControlX, RowY(row)), new Vector2(ControlWidth, 10f * Texel), new Vector2(0f, 0.5f));

        float half = 3f * Texel;   // half the knob's width, so its centre can reach both ends
        var track = NewImage(root, "Track", Load("slider_track_wood"), Vector2.zero, Vector2.zero, Vector2.zero);
        Slice(track);
        Band(track.rectTransform, 0f, 0f);
        var fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
        fillArea.SetParent(root, false);
        Band(fillArea, half, half);   // same span as the knob's centre, so the fill ends right under the knob
        var fill = NewImage(fillArea, "Fill", Load("slider_fill_wood"), Vector2.zero, Vector2.zero, Vector2.zero);
        Slice(fill);
        // The slider only moves the fill's anchors; these offsets stay: start at the track's left end.
        fill.rectTransform.offsetMin = new Vector2(-half, 0f);
        fill.rectTransform.offsetMax = Vector2.zero;
        var handleArea = new GameObject("Handle Area", typeof(RectTransform)).GetComponent<RectTransform>();
        handleArea.SetParent(root, false);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(half, 0f);
        handleArea.offsetMax = new Vector2(-half, 0f);
        var knob = NewImage(handleArea, "Knob", Load("slider_knob_wood"), Vector2.zero, Vector2.zero, new Vector2(6f * Texel, 0f));
        knob.raycastTarget = true;

        var slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = knob.rectTransform;
        slider.targetGraphic = knob;
        slider.transition = Selectable.Transition.None;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 100f;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(Mathf.Round(level * 100f));
        track.raycastTarget = true;   // clicking the track jumps the knob there

        var value = Label(panel, text + " Value", "", 64, TextAnchor.MiddleRight, Ink);
        Place(value.rectTransform, new Vector2(1f, 1f), new Vector2(-ValueRight, RowY(row)), new Vector2(150f, 64f), new Vector2(1f, 0.5f));
        value.text = Mathf.RoundToInt(slider.value) + "%";
        valueLabel = value;
        slider.onValueChanged.AddListener(v =>
        {
            value.text = Mathf.RoundToInt(v) + "%";
            apply(v / 100f);
        });
        return slider;
    }

    Button TextButton(RectTransform parent, string text, Vector2 bottomCentre)
    {
        var image = NewImage(parent, text, Load("button_wood_normal"), new Vector2(0.5f, 0f), bottomCentre, new Vector2(280f, 84f));
        Slice(image);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Load("button_wood_hover"),
            selectedSprite = Load("button_wood_hover"),
            pressedSprite = Load("button_wood_pressed"),
        };
        var label = Label(image.rectTransform, "Label", text, 48, TextAnchor.MiddleCenter, HeaderInk);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(8f, 6f);
        label.rectTransform.offsetMax = new Vector2(-8f, -4f);
        return button;
    }

    Button IconButton(RectTransform parent, string name, string sprite, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var image = NewImage(parent, name, Load(sprite + "_normal"), anchor, position, size);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Load(sprite + "_hover"),
            pressedSprite = Load(sprite + "_pressed"),
        };
        return button;
    }

    // ------------------------------------------------------------------ helpers
    static Sprite Load(string name) => Resources.Load<Sprite>(Art + name);

    static void Slice(Image image)
    {
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = PpuMultiplier;
    }

    /// A horizontal band through the middle of the slider, as tall as the kit's track (4 kit pixels).
    static void Band(RectTransform rect, float left, float right)
    {
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.sizeDelta = new Vector2(0f, 4f * Texel);
        rect.offsetMin = new Vector2(left, rect.offsetMin.y);
        rect.offsetMax = new Vector2(-right, rect.offsetMax.y);
    }

    static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static Image NewImage(RectTransform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = image.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    Text Label(RectTransform parent, string name, string value, int size, TextAnchor alignment, Color color)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.rectTransform.SetParent(parent, false);
        text.font = font;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.text = value;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.alignByGeometry = true;   // the bitmap font has no ascent: centre on the letters
        text.gameObject.AddComponent<BitmapTextPixelScale>();
        return text;
    }
}
