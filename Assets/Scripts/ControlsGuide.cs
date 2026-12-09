using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// "Controls" dialog shown at the start of each mode (Story, 2 Players, Endless), once per mode per session.
/// A red "?" button next to the shop cart reopens it at any time.
/// It draws the keyboard like a key map: W / A / S / D and the arrow keys as two clusters, then a row with the
/// other keys this mode uses (Space, Shift, E, Q, Enter, Tab, R). An animated walkthrough then lights up and
/// "presses" one group of keys at a time and shows what it does underneath, looping through every control.
/// Each page stays 5 s; < > at the sides (or Left / Right, A / D) turn the pages by hand.
/// Enter (or Esc, or H), or the arrow button at the bottom right, skips it. The game is paused while it is open.
/// Keys are wood key prompts from the Cozy Pixel UI Kit; W A S D and the arrows are matching caps made in the
/// kit's palette (key_w_wood ... key_right_wood).
public sealed class ControlsGuide : MonoBehaviour
{
    const string Art = "ShopUI/";
    const float KeyScale = 4f;              // canvas units per kit pixel (keys are 14 kit pixels tall)
    const float CapSize = 14f * KeyScale;
    const float ClusterPitch = CapSize + 8f;
    const float StepSeconds = 5f;           // each page stays this long unless < > (or Left / Right) turn it
    const float BeatSeconds = 0.6f;         // one key press per beat
    const float PressSeconds = 0.2f;
    const float PressDepth = 2f * KeyScale; // pressed keys sink two kit pixels

    static readonly Color FoxyInk = new Color32(196, 92, 20, 255);
    static readonly Color VillainInk = new Color32(112, 58, 176, 255);
    static readonly Color LitTint = new Color32(255, 222, 130, 255);   // active keys glow warm yellow
    static readonly Color IdleTint = new Color(1f, 1f, 1f, 0.38f);     // the others fade back

    static readonly HashSet<string> shownModes = new HashSet<string>();
    static bool bootstrapped;
    /// True while the guide is on screen (Helper's chapter intro waits for it).
    public static bool AnyOpen { get; private set; }

    struct Step
    {
        public string[] keys;
        public string who;
        public Color whoColor;
        public string text;
    }

    sealed class KeyView
    {
        public Image image;
        public Vector2 rest;
    }

    readonly Dictionary<string, KeyView> keys = new Dictionary<string, KeyView>();
    readonly List<Step> steps = new List<Step>();
    StoryDialogTheme theme;
    Font font;
    Text whoLabel, usageLabel, progressLabel;
    int step = -1;
    float stepStarted;
    float previousTimeScale;
    GameObject previousSelection;
    GameObject dialog;
    bool closing;

    // ------------------------------------------------------------------ bootstrap
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (bootstrapped) return;
        bootstrapped = true;
        SceneManager.sceneLoaded += (scene, mode) => CreateForScene();
        CreateForScene();
    }

    static void CreateForScene()
    {
        if (FindAnyObjectByType<FoxyController>() == null || FindAnyObjectByType<ControlsGuide>() != null) return;
        new GameObject("Controls Guide").AddComponent<ControlsGuide>();
    }

    static string ModeKey()
    {
        // The skill test scenes show it on their first start, whatever was shown before.
        var scene = SceneManager.GetActiveScene().name;
        if (scene.StartsWith("SkillTest_")) return "test:" + scene;
        bool story = FindAnyObjectByType<StoryChapterFinish>() != null;
        if (story) return TwoPlayerSettings.Enabled ? "2p" : "story";
        return "endless";
    }

    // One frame after the scene starts: every other builder (chapter intro, 2P match, the chapter's challenge
    // with its hint signs) exists by then, and the time scale they set is the one to restore.
    IEnumerator Start()
    {
        yield return null;
        string mode = ModeKey();
        theme = FindAnyObjectByType<StoryChapterFinish>()?.DialogTheme ?? default;
        font = Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildSteps(mode);
        BuildReopenButton();
        if (shownModes.Add(mode)) Open();
    }

    /// Opens the guide (from the start of the mode or the "?" button) and pauses the game.
    void OnDestroy() => AnyOpen = false;   // e.g. the scene was reloaded with the guide open

    public void Open()
    {
        if (dialog != null || steps.Count == 0 || HelperDialog.IsOpen) return;
        Build();
        AnyOpen = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        // Whatever the dialog underneath selected (e.g. the intro's Start button) must not take this Enter.
        previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        EventSystem.current?.SetSelectedGameObject(null);
        step = -1;
        NextStep();
    }

    /// Red "?" (the kit's berry question button) one HUD slot left of the shop cart, like the cart sits
    /// left of the gear. Falls back to its own corner canvas if there is no cart.
    void BuildReopenButton()
    {
        RectTransform parent;
        Vector2 anchor, pivot, position, size;
        float slotSpacing;
        var cart = GameObject.Find("Shop Cart");
        if (cart != null)
        {
            var cr = (RectTransform)cart.transform;
            parent = (RectTransform)cr.parent;
            anchor = cr.anchorMin;
            pivot = cr.pivot;
            size = cr.sizeDelta;
            var gear = GameObject.Find("Pause Button") ?? GameObject.Find("Settings Gear");
            slotSpacing = gear != null ? ((RectTransform)gear.transform).anchoredPosition.x - cr.anchoredPosition.x : size.x * 2f;
            position = cr.anchoredPosition - new Vector2(slotSpacing, 0f);
        }
        else
        {
            var holder = new GameObject("Controls Guide Button", typeof(RectTransform));
            holder.transform.SetParent(transform, false);
            var canvas = holder.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 101;
            var scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1f;
            holder.AddComponent<GraphicRaycaster>();
            parent = (RectTransform)holder.transform;
            anchor = new Vector2(1f, 1f);
            pivot = new Vector2(0.5f, 0.5f);
            size = new Vector2(54f, 54f);
            position = new Vector2(-24f - 27f - 300f, -44f);
            slotSpacing = size.x * 2f;
        }

        AddCornerButton("Controls Guide (?)", "btn_question_berry", "h", Open, position);
        var intro = FindAnyObjectByType<HelperIntro>();
        if (intro == null) return;

        var helper = AddCornerButton("Helper Guide (O)", "button_slate", "o", intro.Replay,
            position - new Vector2(slotSpacing, 0f));
        helper.type = Image.Type.Sliced;
        helper.preserveAspect = false;
        var moon = NewImage(helper.rectTransform, "Helper Moon", Resources.Load<Sprite>(Art + "icon_moon"),
            Vector2.zero, size * 0.6f);
        moon.preserveAspect = true;
        moon.transform.SetAsFirstSibling();

        Image AddCornerButton(string title, string spriteBase, string key, UnityEngine.Events.UnityAction clicked, Vector2 at)
        {
            var image = new GameObject(title, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rt = image.rectTransform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = at;
            rt.sizeDelta = size;
            image.sprite = Resources.Load<Sprite>(Art + spriteBase + "_normal");
            image.preserveAspect = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = Resources.Load<Sprite>(Art + spriteBase + "_hover"),
                pressedSprite = Resources.Load<Sprite>(Art + spriteBase + "_pressed"),
            };
            button.onClick.AddListener(clicked);
            KeyPrompt.AddBadge(rt, key);
            return image;
        }
    }

    void BuildSteps(string mode)
    {
        const string Foxy = "Foxy", Villain = TwoPlayerHud.VillainName, Both = "Both players";
        Add(Foxy, FoxyInk, "Move left and right", "a", "d", "left", "right");
        Add(Foxy, FoxyInk, "Jump", "w", "up");
        Add(Foxy, FoxyInk, "Crouch", "s", "down");
        if (FindAnyObjectByType<Ladder>() != null)
            Add(Foxy, FoxyInk, "Climb ladders", "w", "s", "up", "down");
        Add(Foxy, FoxyInk, "Hold to boost (uses the power bar)", "shift");
        if (FindAnyObjectByType<Level1Challenge>() != null)
            Add(Foxy, FoxyInk, "Open a hint next to a sign", "space");
        // Shop skills
        Add(Foxy, FoxyInk, "Open the shop to buy skills", "b");
        Add(Foxy, FoxyInk, "Pick a skill from the hotbar", "1", "2", "3", "4");
        Add(Foxy, FoxyInk, "Use the skill", "space");
        Add(Foxy, FoxyInk, "In a window: the main button / back", "space", "x");
        Add(Foxy, FoxyInk, "Pause the game", "p");
        Add(Foxy, FoxyInk, "Show these controls again", "h");
        if (FindAnyObjectByType<HelperIntro>() != null)
            Add(Foxy, FoxyInk, "Replay Helper's chapter guide", "o");
        if (mode == "endless")
            Add(Foxy, FoxyInk, "Auto Run on / off", "r");
        if (mode == "2p")
        {
            Add(Both, theme.Ink, "Start your turn", "space");
            Add(Villain, VillainInk, "Fly", "w", "a", "s", "d", "up", "left", "down", "right");
            Add(Villain, VillainInk, "Switch tool", "q", "e");
            Add(Villain, VillainInk, "Place the tool", "enter");
            Add(Both, theme.Ink, "End your turn early", "tab");
        }
    }

    void Add(string who, Color color, string text, params string[] stepKeys) =>
        steps.Add(new Step { keys = stepKeys, who = who, whoColor = color, text = text });

    // ------------------------------------------------------------------ build
    void Build()
    {
        dialog = new GameObject("Controls Dialog", typeof(RectTransform));
        dialog.transform.SetParent(transform, false);
        var canvas = dialog.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 340;   // above the chapter intro (320) and the 2P HUD
        var scaler = dialog.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        dialog.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
        {
            var events = new GameObject("Controls Guide Event System");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();
        }

        var root = (RectTransform)dialog.transform;
        var dim = NewImage(root, "Dim", null, Vector2.zero, Vector2.zero);
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.color = new Color(0.054f, 0.035f, 0.043f, 0.74f);
        dim.raycastTarget = true;

        var window = NewImage(root, "Window", theme.Load("window_cream"), Vector2.zero, new Vector2(1360f, 780f));
        window.type = Image.Type.Sliced;
        var w = window.rectTransform;

        Label(w, "Title", "Controls", 96, new Vector2(0f, 300f), new Vector2(1000f, 110f), theme.Ink);

        // W A S D   or   arrows
        Cluster(w, new Vector2(-300f, 92f), "w", "a", "s", "d");
        Label(w, "Or", "or", 48, new Vector2(0f, 92f), new Vector2(120f, 60f), theme.MutedInk);
        Cluster(w, new Vector2(300f, 92f), "up", "left", "down", "right");

        // The other keys this mode uses
        var others = new List<string>();
        foreach (var k in new[] { "space", "shift", "b", "1", "2", "3", "4", "x", "p", "h", "o", "e", "q", "enter", "tab", "r" })
            foreach (var s in steps)
                if (System.Array.IndexOf(s.keys, k) >= 0) { others.Add(k); break; }
        // One row at full size; else one row a size smaller (3 units per kit pixel, Level 1); else (2 Players, many
        // keys) two rows at that same size, so no key gets smaller than in Level 1.
        const float maxRow = 1100f;   // clear of the < > page arrows at the sides
        float rowScale = KeyScale, gap = 32f;
        var rows = new List<List<string>> { others };
        if (RowWidth(others, rowScale, gap) > maxRow)
        {
            rowScale = 3f;
            gap = 20f;
            if (RowWidth(others, rowScale, gap) > maxRow)
            {
                // Split where the first row reaches half the width, so both rows are about as long.
                float half = RowWidth(others, rowScale, gap) * 0.5f, run = -gap;
                int split = 0;
                while (split < others.Count && run + KeyPrompt.Width(others[split], rowScale) + gap <= half + 1f)
                    run += KeyPrompt.Width(others[split++], rowScale) + gap;
                rows = new List<List<string>> { others.GetRange(0, split), others.GetRange(split, others.Count - split) };
            }
        }
        float rowPitch = 14f * rowScale + 12f;
        float y = -62f + (rows.Count - 1) * rowPitch * 0.5f;   // centred on where the single row sits
        foreach (var row in rows)
        {
            float x = -RowWidth(row, rowScale, gap) * 0.5f;
            foreach (var k in row)
            {
                float width = KeyPrompt.Width(k, rowScale);
                AddKey(w, k, new Vector2(x + width * 0.5f, y), rowScale);
                x += width + gap;
            }
            y -= rowPitch;
        }

        // What the lit keys do
        whoLabel = Label(w, "Who", "", 48, new Vector2(0f, -168f), new Vector2(1000f, 56f), theme.Ink);
        usageLabel = Label(w, "Usage", "", 64, new Vector2(0f, -232f), new Vector2(1200f, 76f), theme.Ink);

        // Footer: step counter (left), skip (right)
        progressLabel = Label(w, "Progress", "", 32, new Vector2(-560f, -330f), new Vector2(160f, 44f), theme.MutedInk);
        // Skip: the slate Enter key and the slate arrow button side by side (no words needed).
        // Same height as the Enter key (14 kit pixels at 4 units = 56): the 18 px button at 3 units each = 54.
        const float arrowSize = 18f * 3f;
        var skip = NewImage(w, "Skip", Resources.Load<Sprite>(Art + "btn_arrow_right_slate_normal"), new Vector2(600f, -326f),
            new Vector2(arrowSize, arrowSize));
        skip.raycastTarget = true;
        var button = skip.gameObject.AddComponent<Button>();
        button.targetGraphic = skip;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Resources.Load<Sprite>(Art + "btn_arrow_right_slate_hover"),
            pressedSprite = Resources.Load<Sprite>(Art + "btn_arrow_right_slate_pressed"),
        };
        button.onClick.AddListener(Close);
        // Space closes it, like the main button of any window (ButtonKey); X too, Enter / Esc / H still work.
        var spaceSprite = Resources.Load<Sprite>(Art + "key_space_slate");
        float spaceWidth = spaceSprite != null ? spaceSprite.rect.width / 3f : 37f;   // kit pixels (48 px edition)
        var space = NewImage(w, "Space Key", spaceSprite, Vector2.zero, new Vector2(spaceWidth * KeyScale, 14f * KeyScale));
        space.rectTransform.anchoredPosition = new Vector2(600f - arrowSize * 0.5f - 12f - spaceWidth * KeyScale * 0.5f, -326f);

        // < > at the middle of the sides: turn the pages by hand
        PageArrow(w, "left", -620f, () => Turn(-1));
        PageArrow(w, "right", 620f, () => Turn(+1));
    }

    void PageArrow(RectTransform window, string direction, float x, UnityEngine.Events.UnityAction onClick)
    {
        // The kit's play triangle (as on Helper's "next"; mirrored for "previous"): 8x9 kit pixels, 6 units per
        // kit pixel; the whole rectangle is clickable.
        var image = NewImage(window, direction == "left" ? "Previous" : "Next",
            Resources.Load<Sprite>(Art + (direction == "left" ? "icon_play_left" : "icon_play")), new Vector2(x, 0f),
            new Vector2(48f, 54f));
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.transition = Selectable.Transition.ColorTint;   // a little darker on hover, more when pressed
        var colors = ColorBlock.defaultColorBlock;
        colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.05f;
        button.colors = colors;
        button.onClick.AddListener(onClick);
    }

    /// One page back (-1) or on (+1); the page then stays its full time again.
    void Turn(int direction)
    {
        step = (step + direction - 1 + steps.Count * 2) % steps.Count;   // NextStep adds the last 1
        NextStep();
    }

    /// Inverted-T key cluster: top key, then three below.
    void Cluster(RectTransform parent, Vector2 center, string top, string left, string middle, string right)
    {
        AddKey(parent, top, center + new Vector2(0f, ClusterPitch * 0.5f));
        AddKey(parent, left, center + new Vector2(-ClusterPitch, -ClusterPitch * 0.5f));
        AddKey(parent, middle, center + new Vector2(0f, -ClusterPitch * 0.5f));
        AddKey(parent, right, center + new Vector2(ClusterPitch, -ClusterPitch * 0.5f));
    }

    static float RowWidth(List<string> row, float scale, float gap)
    {
        float total = -gap;
        foreach (var k in row) total += KeyPrompt.Width(k, scale) + gap;
        return total;
    }

    void AddKey(RectTransform parent, string key, Vector2 position, float scale = KeyScale)
    {
        var image = KeyPrompt.Add(parent, key, new Vector2(0.5f, 0.5f), position, new Vector2(0.5f, 0.5f), scale);
        keys[key] = new KeyView { image = image, rest = position };
    }

    // ------------------------------------------------------------------ animation
    bool pausedLastFrame;   // another window had the game paused: the H that closed it must not open this

    void LateUpdate() => pausedLastFrame = Time.timeScale <= 0f && dialog == null;

    void Update()
    {
        var kb = Keyboard.current;
        // H opens the guide (as the ? button does) and closes it again.
        if (dialog == null && !closing)
        {
            if (kb != null && kb.hKey.wasPressedThisFrame && !pausedLastFrame && Time.timeScale > 0f && steps.Count > 0)
                Open();
            return;
        }
        if (dialog == null || closing) return;

        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame ||
                           kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                           kb.escapeKey.wasPressedThisFrame || (kb.hKey.wasPressedThisFrame && Time.unscaledTime - stepStarted > 0.1f)))
        {
            Close();
            return;
        }

        if (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)) Turn(-1);
        else if (kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)) Turn(+1);

        float t = Time.unscaledTime - stepStarted;
        if (t >= StepSeconds) { NextStep(); t = 0f; }

        // Lit keys sink and glow on every beat, like someone tapping them.
        bool down = (t % BeatSeconds) < PressSeconds;
        var lit = steps[step].keys;
        foreach (var pair in keys)
        {
            bool active = System.Array.IndexOf(lit, pair.Key) >= 0;
            var view = pair.Value;
            view.image.color = active ? (down ? LitTint : Color.white) : IdleTint;
            view.image.rectTransform.anchoredPosition = view.rest + (active && down ? new Vector2(0f, -PressDepth) : Vector2.zero);
        }
    }

    void NextStep()
    {
        step = (step + 1) % steps.Count;
        stepStarted = Time.unscaledTime;
        var s = steps[step];
        whoLabel.text = s.who;
        whoLabel.color = s.whoColor;
        usageLabel.text = s.text;
        progressLabel.text = $"{step + 1} / {steps.Count}";
    }

    void Close()
    {
        if (closing) return;
        closing = true;
        AnyOpen = false;
        Time.timeScale = previousTimeScale;
        dialog.SetActive(false);
        StartCoroutine(RestoreSelectionAndDestroy());
    }

    /// Give the selection back a frame later, so the Enter that closed this doesn't also press the intro's button.
    IEnumerator RestoreSelectionAndDestroy()
    {
        yield return null;
        if (previousSelection && EventSystem.current) EventSystem.current.SetSelectedGameObject(previousSelection);
        Destroy(dialog);
        dialog = null;
        keys.Clear();
        closing = false;
    }

    // ------------------------------------------------------------------ helpers
    static Image NewImage(RectTransform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = image.rectTransform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    Text Label(RectTransform parent, string name, string value, int size, Vector2 position, Vector2 box, Color color)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        var rt = text.rectTransform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = position;
        rt.sizeDelta = box;
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.text = value;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.supportRichText = false;
        // Centre on the letters themselves: the bitmap font has no ascent, so plain middle alignment draws the
        // text above the middle of its box (and above icons / keys beside it).
        text.alignByGeometry = true;
        text.gameObject.AddComponent<BitmapTextPixelScale>();
        return text;
    }
}
