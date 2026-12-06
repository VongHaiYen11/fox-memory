using UnityEngine;
using UnityEngine.UI;

/// Two-player overlay. Right column, under the shop cart and settings gear (the blood / power bars and the
/// counters own the top left): a clock with the turn's countdown, the villain's purple energy bar, and during
/// the villain's turn a wood "Villain tools" window: the 4 tools with a checkbox each (the selected one is ticked
/// and lit, ones the villain can't afford are greyed out and skipped by Q / E), then the controls.
/// Between turns a "pass the keyboard" dialog uses the same window as the Level hint dialog.
/// All text is the 16 px bitmap font at multiples of 16 with BitmapTextPixelScale and no outline / shadow
/// (those double every stroke and read as blur). Each piece of info over the level sits on its own colour of
/// the kit's textfield with matching dark ink: timer = slate, energy = berry, messages = cream.
/// At the start the villain (shown to players as "Shade") taunts Foxy in a mint speech bubble above their head,
/// with a wood "Shade" nametag on its top-left corner, typed out, with a blinking ">" that skips it.
/// Whose turn it is shows on a ribbon near the top centre: mint for Foxy, night for the villain.
public sealed class TwoPlayerHud : MonoBehaviour
{
    const string Art = "ShopUI/";
    static readonly Color AlertInk = new Color32(176, 40, 32, 255);
    // Darker turn colours for text on the cream dialog window.
    static readonly Color FoxyInk = new Color32(196, 92, 20, 255);
    static readonly Color VillainInk = new Color32(112, 58, 176, 255);
    static readonly Color WoodInk = new Color32(66, 38, 34, 255);
    static readonly Color WoodMuted = new Color32(150, 118, 96, 255);
    static readonly Color HeaderInk = new Color32(255, 246, 221, 255);
    static readonly Color SlateInk = new Color32(58, 69, 96, 255);
    static readonly Color BerryInk = new Color32(122, 42, 78, 255);

    // Kit sprites are the 48 px edition (3 px per kit pixel); drawn at 2 canvas units per kit pixel.
    const float KitPpuMultiplier = 1.5f;
    const float Texel = 2f;

    // Right column
    const float SideInset = 24f;
    const float ColumnWidth = 280f;
    const float TurnTop = 92f;             // below the cart / gear row
    const float RibbonTop = 76f;           // below the gem / piece counters
    const float RibbonTexel = 4f;          // canvas units per kit pixel for the ribbon
    const float EnergyTop = 146f;
    const float GuideTop = 238f;

    // Energy bar: same kit frame and size as the GameHUD bars (144x24 px drawn at 1.5x).
    const float BarScale = 1.5f;
    const float BarWidth = 144f * BarScale, BarHeight = 24f * BarScale, BarInset = 6f * BarScale;

    // Guide window: header is the top 17 kit pixels, sides 6.
    const float GuideHeader = 17f * Texel, GuideBorder = 6f * Texel;
    const float RowPitch = 40f, RowHeight = 36f, RowPad = 4f;

    TwoPlayerMatch match;
    Font font;
    Text turnLabel, timerLabel, energyLabel, bannerTitle, bannerBody, messageLabel;
    GameObject turnPanel, banner, ribbonObject, energyRow, guide, messagePanel;
    Image energyFill, ribbon;
    Sprite foxyRibbon, villainRibbon;
    Texture2D energyTexture;
    StoryDialogTheme theme;
    float messageUntil;

    // Villain's taunt
    RectTransform tauntBubble;
    Image tauntFrame;
    Text tauntText, tauntName;
    Image tauntNext;
    string tauntLine;
    float tauntShownAt;
    Transform tauntSpeaker;
    Color tauntNextTint = Color.white;
    public bool TauntSkipped { get; private set; }
    const float TauntTypeSpeed = 30f;   // characters per second

    readonly Image[] toolSlots = new Image[4];
    readonly Text[] toolNames = new Text[4];
    readonly Text[] toolCosts = new Text[4];
    readonly Image[] toolChecks = new Image[4];
    Sprite slotNormal, slotSelected, checkOn, checkOff;

    public static TwoPlayerHud Create(TwoPlayerMatch match)
    {
        var hud = new GameObject("Two Player HUD").AddComponent<TwoPlayerHud>();
        hud.transform.SetParent(match.transform, false);
        hud.match = match;
        hud.Build();
        match.Villain.Message += hud.ShowMessage;
        return hud;
    }

    void Build()
    {
        font = Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 102;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 1f;
        gameObject.AddComponent<GraphicRaycaster>();   // only the taunt's ">" takes clicks
        AutoRunToggle.EnsureEventSystem();

        theme = FindAnyObjectByType<StoryChapterFinish>()?.DialogTheme ?? default;
        var root = (RectTransform)transform;

        // Timer: the kit's clock icon and the seconds counting down
        var timer = TopRight("Timer", root, 0f, -TurnTop, new Vector2(140f, 44f));
        var panel = timer.gameObject.AddComponent<Image>();
        Textfield(panel, "slate");
        turnPanel = timer.gameObject;
        Img(timer, "Clock", Resources.Load<Sprite>(Art + "icon_clock"), new Vector2(0f, 0.5f), new Vector2(14f, 0f),
            new Vector2(10f * 4f, 9f * 4f), new Vector2(0f, 0.5f));
        timerLabel = NewText(timer, "Seconds", 48, TextAnchor.MiddleRight, Stretch(60f, -16f));
        timerLabel.color = SlateInk;

        // Whose turn: ribbon near the top centre, below the counters row
        ribbon = Img(root, "Turn Ribbon", null, new Vector2(0.5f, 1f), new Vector2(0f, -RibbonTop),
            new Vector2(260f, 15f * RibbonTexel), new Vector2(0.5f, 1f));
        ribbon.type = Image.Type.Sliced;
        ribbon.pixelsPerUnitMultiplier = 3f / RibbonTexel;
        ribbonObject = ribbon.gameObject;
        turnLabel = NewText(ribbon.rectTransform, "Turn", 48, TextAnchor.MiddleCenter, null);
        var tr = turnLabel.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(0.5f, 0.5f);
        tr.anchoredPosition = new Vector2(0f, -6f * RibbonTexel);   // middle of the ribbon's band (kit rows 1-11)
        tr.sizeDelta = new Vector2(-10f * RibbonTexel, 11f * RibbonTexel);
        turnLabel.color = HeaderInk;

        BuildEnergyBar(root);
        BuildGuide(root);

        // Message, lower centre, on a textfield
        var message = Img(root, "Message", null, new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(640f, 52f));   // fits the longest message at 48
        Textfield(message, "cream");
        messagePanel = message.gameObject;
        messageLabel = NewText(message.rectTransform, "Text", 48, TextAnchor.MiddleCenter, Stretch(12f, -12f));
        messageLabel.color = AlertInk;
        messagePanel.SetActive(false);

        BuildTauntBubble(root);
        BuildHandoverDialog();
    }

    // ------------------------------------------------------------------ villain's taunt
    // bubble_mint_left: 32x20 kit pixels, tail at the bottom left (its tip about 4.5 px from the left edge).
    const float BubbleTexel = 3f;
    static readonly Vector2 BubbleSize = new Vector2(540f, 124f);
    const float HotbarRight = 160f;   // the shop's item slots down the left edge (sorted above this HUD)
    public const string VillainName = "Shade";
    static readonly Color BubbleInk = new Color32(23, 53, 42, 255);   // the mint bubble's own dark outline colour

    void BuildTauntBubble(RectTransform root)
    {
        var bubble = Img(root, "Taunt Bubble", Resources.Load<Sprite>(Art + "bubble_mint_left"), new Vector2(0f, 0f),
            Vector2.zero, BubbleSize, new Vector2(4.5f * BubbleTexel / BubbleSize.x, 0f));
        bubble.type = Image.Type.Sliced;
        bubble.pixelsPerUnitMultiplier = 3f / BubbleTexel;
        tauntBubble = bubble.rectTransform;
        tauntFrame = bubble;

        tauntText = NewText(tauntBubble, "Line", 32, TextAnchor.UpperLeft, null);
        var tr = tauntText.rectTransform;
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(8f * BubbleTexel, 6f * BubbleTexel + 4f);    // above the tail band
        tr.offsetMax = new Vector2(-6f * BubbleTexel - 30f, -26f);              // clear of the nametag and the ">"
        tauntText.horizontalOverflow = HorizontalWrapMode.Wrap;
        tauntText.supportRichText = true;
        tauntText.alignByGeometry = false;   // multi-line: keep the lines on the font's own grid
        tauntText.color = BubbleInk;
        tauntText.GetComponent<BitmapTextPixelScale>().SetWrapAtPixelSize(true);

        // ">" to skip: the kit's small play icon, blinking at the bottom right
        tauntNext = Img(tauntBubble, "Next", Resources.Load<Sprite>(Art + "icon_play"), new Vector2(1f, 0f),
            new Vector2(-6f * BubbleTexel - 6f, 6f * BubbleTexel + 4f), new Vector2(8f * BubbleTexel, 9f * BubbleTexel),
            new Vector2(1f, 0f));
        tauntNext.raycastTarget = true;
        tauntNextTint = new Color32(42, 106, 76, 255);   // white play icon tinted mint so it shows on the pale bubble
        var next = tauntNext.gameObject.AddComponent<Button>();
        next.targetGraphic = tauntNext;
        next.transition = Selectable.Transition.None;
        next.navigation = new Navigation { mode = Navigation.Mode.None };
        next.onClick.AddListener(() => TauntSkipped = true);

        // "Shade" nametag straddling the bubble's top-left edge (the kit's wood nametag, 24x11 kit pixels)
        var tag = Img(tauntBubble, "Nametag", Resources.Load<Sprite>(Art + "nametag_wood"), new Vector2(0f, 1f),
            new Vector2(18f, 0f), new Vector2(120f, 38f), new Vector2(0f, 0.5f));
        tag.type = Image.Type.Sliced;
        var nameLabel = NewText(tag.rectTransform, "Name", 32, TextAnchor.MiddleCenter, Stretch(8f, -8f));
        nameLabel.color = WoodInk;   // dark ink on the light wood tag
        nameLabel.text = VillainName;
        tauntName = nameLabel;

        tauntBubble.gameObject.SetActive(false);
    }

    /// One line of the opening conversation, in a speech bubble above the speaker's head: Shade in the mint
    /// bubble, Foxy in the wood one, each with their name on the nametag.
    public void ShowTaunt(string line, Transform speaker, bool shade)
    {
        tauntLine = line;
        tauntSpeaker = speaker;
        tauntFrame.sprite = Resources.Load<Sprite>(Art + (shade ? "bubble_mint_left" : "bubble_wood_left"));
        tauntText.color = shade ? BubbleInk : WoodInk;
        tauntNextTint = shade ? (Color)new Color32(42, 106, 76, 255) : WoodInk;
        tauntName.text = shade ? VillainName : "Foxy";
        tauntShownAt = Time.unscaledTime;
        TauntSkipped = false;
        tauntBubble.gameObject.SetActive(true);
        UpdateTaunt();
    }

    public void HideTaunt() => tauntBubble.gameObject.SetActive(false);

    void UpdateTaunt()
    {
        if (!tauntBubble.gameObject.activeSelf) return;

        // Typed out, the rest kept invisible so the line wraps the same way from the first letter.
        int count = Mathf.Min(tauntLine.Length, Mathf.FloorToInt((Time.unscaledTime - tauntShownAt) * TauntTypeSpeed));
        tauntText.text = count >= tauntLine.Length
            ? tauntLine
            : tauntLine.Substring(0, count) + "<color=#00000000>" + tauntLine.Substring(count) + "</color>";
        var tint = tauntNextTint;
        tint.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
        tauntNext.color = tint;

        // Tail tip on the speaker's head; the bubble stays on screen.
        var cam = Camera.main;
        var sr = tauntSpeaker ? tauntSpeaker.GetComponent<SpriteRenderer>() : null;
        if (cam == null || sr == null) return;
        var head = new Vector3(sr.bounds.center.x, sr.bounds.max.y, 0f);
        var canvasRect = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, cam.WorldToScreenPoint(head), null, out var local);
        var size = canvasRect.rect.size;
        var pos = local + size * 0.5f;   // bubble is anchored to the bottom-left corner
        float leftOfTip = tauntBubble.pivot.x * BubbleSize.x;
        pos.x = Mathf.Clamp(pos.x, HotbarRight + leftOfTip, size.x - (BubbleSize.x - leftOfTip) - 8f);
        pos.y = Mathf.Clamp(pos.y, 8f, size.y - BubbleSize.y - 8f - 20f);   // room for the nametag above
        tauntBubble.anchoredPosition = pos;
    }

    // ------------------------------------------------------------------ energy
    void BuildEnergyBar(RectTransform root)
    {
        const float rowHeight = BarHeight + 48f;
        // Shade's portrait on the right, the bar, its bolt and the text moved left of it.
        const float avatar = GameHUD.AvatarSize + GameHUD.AvatarGap;
        var row = TopRight("Energy", root, 0f, -EnergyTop, new Vector2(ColumnWidth + avatar, rowHeight));
        energyRow = row.gameObject;
        GameHUD.Avatar(row, new Vector2(1f, 1f), new Vector2(0f, -rowHeight * 0.5f), "window_mint",
            "Characters/avatar_shade", "Shade Avatar");

        var frame = Img(row, "Energy Bar", Resources.Load<Sprite>(Art + "bar_frame_cream"), new Vector2(1f, 1f),
            new Vector2(-avatar, 0f), new Vector2(BarWidth, BarHeight));
        frame.type = Image.Type.Sliced;

        Img(row, "Energy Icon", Resources.Load<Sprite>(Art + "icon_bolt"), new Vector2(1f, 1f),
            new Vector2(-avatar - BarWidth - 22f, -BarHeight * 0.5f), new Vector2(24f, 27f), new Vector2(0.5f, 0.5f));

        energyFill = Img(frame.rectTransform, "Energy Fill", PurpleFillSprite(), Vector2.zero, Vector2.zero, Vector2.zero);
        var fr = energyFill.rectTransform;
        fr.anchorMin = Vector2.zero;
        fr.anchorMax = Vector2.one;
        fr.offsetMin = new Vector2(BarInset, BarInset);
        fr.offsetMax = new Vector2(-BarInset, -BarInset);
        energyFill.type = Image.Type.Filled;
        energyFill.fillMethod = Image.FillMethod.Horizontal;
        energyFill.fillOrigin = (int)Image.OriginHorizontal.Left;

        var backing = Img(row, "Energy Text Panel", null, new Vector2(1f, 1f), new Vector2(-avatar, -BarHeight - 4f),
            new Vector2(BarWidth, 44f));
        Textfield(backing, "berry");
        energyLabel = NewText(backing.rectTransform, "Energy Text", 48, TextAnchor.MiddleCenter, Stretch(8f, -8f));
        energyLabel.color = BerryInk;
    }

    /// Pixel-art purple fill (shade, body, highlight), point-filtered like the kit's bar fills.
    Sprite PurpleFillSprite()
    {
        Color32[] rows = // bottom to top
        {
            new Color32(92, 46, 150, 255), new Color32(146, 84, 220, 255), new Color32(146, 84, 220, 255),
            new Color32(146, 84, 220, 255), new Color32(176, 120, 240, 255), new Color32(214, 178, 255, 255),
        };
        energyTexture = new Texture2D(1, rows.Length) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        energyTexture.SetPixels32(rows);
        energyTexture.Apply();
        return UnityEngine.Sprite.Create(energyTexture, new Rect(0, 0, 1, rows.Length), new Vector2(0.5f, 0.5f), 100f);
    }

    // ------------------------------------------------------------------ villain tools guide
    void BuildGuide(RectTransform root)
    {
        slotNormal = Resources.Load<Sprite>(Art + "slot_wood_normal");
        // Selected tool: the kit's berry slot, a different colour from the wood rows so it is easy to spot.
        slotSelected = Resources.Load<Sprite>(Art + "slot_berry_selected");
        checkOn = Resources.Load<Sprite>(Art + "checkbox_wood_on");
        checkOff = Resources.Load<Sprite>(Art + "checkbox_wood_off");

        string[] names = { "Platform", "Delete", "Spike", "Enemy" };
        const int rows = 8;
        float height = GuideHeader + RowPad + rows * RowPitch + GuideBorder;
        var window = TopRight("Villain Tools", root, 0f, -GuideTop, new Vector2(ColumnWidth, height));
        var frame = window.gameObject.AddComponent<Image>();
        frame.sprite = Resources.Load<Sprite>(Art + "window_titled_wood");
        frame.type = Image.Type.Sliced;
        frame.pixelsPerUnitMultiplier = KitPpuMultiplier;
        frame.raycastTarget = false;
        guide = window.gameObject;

        var title = NewText(window, "Title", 32, TextAnchor.MiddleCenter, null);
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -10.5f * Texel);   // header band centre
        title.rectTransform.sizeDelta = new Vector2(-2f * GuideBorder, 30f);
        title.color = HeaderInk;
        title.text = VillainName + "'s tools";

        for (int i = 0; i < 4; i++)
        {
            var slot = Row(window, i, null);
            toolSlots[i] = slot;
            // Checkbox: 10x10 kit pixels
            toolChecks[i] = Img(slot.rectTransform, "Check", checkOff, new Vector2(0f, 0.5f), new Vector2(8f, 0f),
                new Vector2(10f * Texel, 10f * Texel), new Vector2(0f, 0.5f));
            toolNames[i] = RowText(slot, names[i], TextAnchor.MiddleLeft, 38f, WoodInk);
            toolCosts[i] = RowText(slot, VillainController.Cost((VillainController.Tool)i).ToString(),
                TextAnchor.MiddleRight, 0f, VillainInk);
            var bolt = Img(slot.rectTransform, "Cost Icon", Resources.Load<Sprite>(Art + "icon_bolt"), new Vector2(1f, 0.5f),
                new Vector2(-10f, 0f), new Vector2(16f, 18f), new Vector2(1f, 0.5f));
            bolt.preserveAspect = true;
            toolCosts[i].rectTransform.offsetMax = new Vector2(-30f, 0f);
        }

        var switchRow = Row(window, 4, "q");
        Key(switchRow, "e", 44f);
        RowText(switchRow, "Switch tool", TextAnchor.MiddleLeft, 80f, WoodInk);

        RowText(Row(window, 5, "enter"), "Place", TextAnchor.MiddleLeft, 90f, WoodInk);
        RowText(Row(window, 6, "tab"), "End turn", TextAnchor.MiddleLeft, 66f, WoodInk);

        var fly = Row(window, 7, null);
        string[] arrows = { "left", "up", "down", "right" };
        for (int a = 0; a < arrows.Length; a++)
            Img(fly.rectTransform, "Arrow " + arrows[a], Resources.Load<Sprite>(Art + "icon_arrow_" + arrows[a]),
                new Vector2(0f, 0.5f), new Vector2(10f + a * 21f, 0f), new Vector2(18f, 18f), new Vector2(0f, 0.5f));
        RowText(fly, "Fly / WASD", TextAnchor.MiddleLeft, 98f, WoodInk);

        guide.SetActive(false);
    }

    /// One slot in the guide, with the key prompt sprite (if any) at its left.
    Image Row(RectTransform window, int index, string key)
    {
        float inner = ColumnWidth - 2f * GuideBorder - 8f;
        var slot = Img(window, "Row " + index, slotNormal, new Vector2(0.5f, 1f),
            new Vector2(0f, -GuideHeader - RowPad - index * RowPitch), new Vector2(inner, RowHeight), new Vector2(0.5f, 1f));
        slot.type = Image.Type.Sliced;
        slot.pixelsPerUnitMultiplier = KitPpuMultiplier;
        if (key != null) Key(slot, key, 6f);
        return slot;
    }

    static void Key(Image slot, string key, float x) =>
        KeyPrompt.Add(slot.rectTransform, key, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(0f, 0.5f), Texel);

    Text RowText(Image slot, string value, TextAnchor align, float left, Color color)
    {
        var text = NewText(slot.rectTransform, value, 32, align, Stretch(left, -10f));
        text.color = color;
        text.text = value;
        return text;
    }

    // ------------------------------------------------------------------ handover dialog
    /// Dimmed screen + the themed hint window, title, one line of text and "Press [space] to start"
    /// (the wood Space key prompt, not the word) straight on the window.
    void BuildHandoverDialog()
    {
        var dim = new GameObject("Handover", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        dim.rectTransform.SetParent(transform, false);
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
        dim.color = new Color(0.054f, 0.035f, 0.043f, 0.74f);
        dim.raycastTarget = false;
        banner = dim.gameObject;

        var window = DialogImage(dim.rectTransform, "Window", "window_cream", Vector2.zero, new Vector2(640f, 340f));
        bannerTitle = DialogText(window, "Title", 64, new Vector2(0f, 92f), new Vector2(580f, 70f));
        bannerBody = DialogText(window, "Body", 48, new Vector2(0f, 10f), new Vector2(580f, 56f));
        bannerBody.color = theme.Ink;
        // "Press" | space key | "to start", the group centred on the window.
        const float keyScale = 3f, gap = 12f, lineY = -96f;
        float keyWidth = KeyPrompt.Width("space", keyScale);
        float keyX = -27f;   // offsets the longer "to start" so the whole line looks centred
        KeyPrompt.Add(window.rectTransform, "space", new Vector2(0.5f, 0.5f), new Vector2(keyX, lineY), new Vector2(0.5f, 0.5f), keyScale);
        var press = DialogText(window, "Press", 48, new Vector2(keyX - keyWidth * 0.5f - gap - 70f, lineY), new Vector2(140f, 48f));
        press.alignment = TextAnchor.MiddleRight;
        press.text = "Press";
        var start = DialogText(window, "To Start", 48, new Vector2(keyX + keyWidth * 0.5f + gap + 100f, lineY), new Vector2(200f, 48f));
        start.alignment = TextAnchor.MiddleLeft;
        start.text = "to start";
        banner.SetActive(false);
    }

    Image DialogImage(RectTransform parent, string name, string sprite, Vector2 position, Vector2 size)
    {
        var image = Img(parent, name, theme.Load(sprite), new Vector2(0.5f, 0.5f), position, size, new Vector2(0.5f, 0.5f));
        image.type = Image.Type.Sliced;
        return image;
    }

    Text DialogText(Image parent, string name, int size, Vector2 position, Vector2 box)
    {
        var text = NewText(parent.rectTransform, name, size, TextAnchor.MiddleCenter, null);
        text.rectTransform.anchoredPosition = position;
        text.rectTransform.sizeDelta = box;
        text.color = theme.Ink;
        return text;
    }

    // ------------------------------------------------------------------ update
    void Update()
    {
        var phase = match.Phase;
        bool villain = match.VillainsTurn;
        bool playing = phase == TwoPlayerPhase.FoxyTurn || phase == TwoPlayerPhase.VillainTurn;

        turnPanel.SetActive(playing);
        ribbonObject.SetActive(playing);
        foxyRibbon ??= Resources.Load<Sprite>(Art + "ribbon_mint");
        villainRibbon ??= Resources.Load<Sprite>(Art + "ribbon_night");
        ribbon.sprite = villain ? villainRibbon : foxyRibbon;
        ribbon.enabled = ribbon.sprite != null;
        energyRow.SetActive(playing);
        turnLabel.text = villain ? VillainName : "Foxy";
        timerLabel.text = Mathf.CeilToInt(Mathf.Max(0f, match.TimeLeft)).ToString();

        var v = match.Villain;
        energyFill.fillAmount = (float)v.Energy / VillainController.MaxEnergy;
        energyLabel.text = $"Energy {v.Energy}/{VillainController.MaxEnergy}";

        guide.SetActive(phase == TwoPlayerPhase.VillainTurn);
        if (phase == TwoPlayerPhase.VillainTurn) RefreshTools(v);

        banner.SetActive(phase == TwoPlayerPhase.Handover);
        if (phase == TwoPlayerPhase.Handover)
        {
            bannerTitle.text = villain ? $"Player 2: {VillainName}'s turn!" : "Player 1: Foxy's turn!";
            bannerTitle.color = villain ? VillainInk : FoxyInk;
            bannerBody.text = villain
                ? $"Build traps for {TwoPlayerSettings.TurnSeconds}s."
                : $"Run for {TwoPlayerSettings.TurnSeconds}s.";
        }

        messagePanel.SetActive(Time.unscaledTime < messageUntil && phase == TwoPlayerPhase.VillainTurn);
        UpdateTaunt();
    }

    /// The selected tool is ticked and lit; tools the villain cannot afford are greyed out and never ticked.
    void RefreshTools(VillainController v)
    {
        for (int i = 0; i < toolSlots.Length; i++)
        {
            var tool = (VillainController.Tool)i;
            bool affordable = v.CanUse(tool);
            bool on = affordable && tool == v.Selected;
            toolSlots[i].sprite = on ? slotSelected : slotNormal;
            toolChecks[i].sprite = on ? checkOn : checkOff;
            toolChecks[i].color = affordable ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            toolNames[i].color = on ? BerryInk : affordable ? WoodInk : WoodMuted;
            toolCosts[i].color = on ? BerryInk : affordable ? VillainInk : WoodMuted;
        }
    }

    void ShowMessage(string text)
    {
        messageLabel.text = text;
        messageUntil = Time.unscaledTime + 1.6f;
    }

    void OnDestroy()
    {
        if (match && match.Villain) match.Villain.Message -= ShowMessage;
        if (energyTexture) Destroy(energyTexture);
    }

    // ------------------------------------------------------------------ helpers
    /// A rect in the right column, anchored and pivoted top-right.
    static RectTransform TopRight(string name, RectTransform parent, float x, float y, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(x - SideInset, y);
        rt.sizeDelta = size;
        return rt;
    }

    static Image Img(RectTransform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size,
        Vector2? pivot = null)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = image.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot ?? anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        image.sprite = sprite;
        image.raycastTarget = false;
        image.enabled = sprite != null;
        return image;
    }

    /// The kit's textfield frame (cream / slate / berry / mint) behind a HUD label.
    static void Textfield(Image image, string colour)
    {
        image.sprite = Resources.Load<Sprite>(Art + "textfield_" + colour);
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = KitPpuMultiplier;
        image.color = Color.white;
        image.raycastTarget = false;
        image.enabled = image.sprite != null;
    }

    /// Stretch-to-parent offsets (left inset, right inset as a negative number).
    static Vector4 Stretch(float left, float right) => new Vector4(left, 0f, right, 0f);

    /// Bitmap-font label. `stretch` fills the parent with those insets; otherwise the caller places it.
    Text NewText(RectTransform parent, string name, int size, TextAnchor alignment, Vector4? stretch)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        var rt = text.rectTransform;
        rt.SetParent(parent, false);
        if (stretch is Vector4 s)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(s.x, s.y);
            rt.offsetMax = new Vector2(s.z, s.w);
        }
        text.font = font;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Color.white;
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
