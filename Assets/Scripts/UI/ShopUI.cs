using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// Shop panel + item hotbar for the four gem-bought power-ups.
///
/// Built entirely at runtime from the Cozy Pixel UI Kit sprites in Assets/Resources/ShopUI:
///   - a cart button (icon_cart = the kit's "icons_sheet_33") sits next to the settings gear,
///     spaced the same way the HUD counters are spaced on the left;
///   - the shop window sells 4 items for gems;
///   - a vertical hotbar shows circular item icons, stock counts and active effect timers;
///     clicking one uses it and starts its timed effect on Foxy.
[DefaultExecutionOrder(50)]
public sealed class ShopUI : MonoBehaviour
{
    const string SpriteFolder = "ShopUI/";
    const string CartSprite = "icon_cart";
    const string CloseSprite = "icon_close";
    const string WindowSprite = "window_cream";
    const string SlotSprite = "slot_cream_normal";
    const string SlotSelectedSprite = "slot_cream_selected";
    const string ButtonNormalSprite = "button_cream_normal";
    const string ButtonHoverSprite = "button_cream_hover";
    const string ButtonPressedSprite = "button_cream_pressed";
    const string ButtonDisabledSprite = "button_cream_disabled";
    const string HudGemSprite = "icon_gem";

    const float CartIconSize = 76f;
    // Distance between the top-right HUD buttons (gear, cart, controls "?"), in 720p HUD units: side by side
    // with a small gap, not spread out like the counters.
    const float HudIconPitch = 64f;

    const float HotbarLeftInset = 120f;
    const float HotbarPitch = 146f;
    const float HotbarIconSize = 100f;
    const float HotbarRingSize = 118f;

    static readonly string[] ItemSprites = { "item_redpotion", "item_greenpotion", "item_shield", "item_sword" };

    static readonly string[] ItemNames = { "Red Potion", "Green Potion", "Shield", "Sword" };

    static readonly string[] ItemDescriptions =
    {
        $"Fly freely for {FoxyController.FlyDuration:0} seconds: steer left/right and rise or dive.",
        $"Run on the ceiling for {FoxyController.FlipDuration:0} seconds, then land automatically.",
        "No blood is lost for 10 seconds, though you still get knocked back.",
        "Enemies die on contact for 12 seconds. A sword follows Foxy.",
    };

    const int SortingOrder = 300;

    static readonly Color Ink = new Color32(0x42, 0x26, 0x22, 255);
    static readonly Color PaperDim = new Color32(0xD5, 0xCE, 0xBA, 255);

    static bool bootstrapTried;

    StoryDialogTheme theme;

    Sprite LoadSprite(string name, bool useTheme = true)
    {
        var sprite = useTheme ? theme.Load(name) : Resources.Load<Sprite>(SpriteFolder + name);
        if (sprite == null)
            Debug.LogWarning($"[ShopUI] Missing 'Assets/Resources/{SpriteFolder}{name}.png'. " +
                             "Run 'Fox Memory > Copy Shop UI Sprites' in the editor.");
        return sprite;
    }

    static Font LoadFont()
    {
        var font = Resources.Load<Font>(SpriteFolder + "Monogram Bitmap");
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (bootstrapTried)
            return;
        bootstrapTried = true;

        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => CreateForScene();
        CreateForScene();
    }

    static void CreateForScene()
    {
        if (FindAnyObjectByType<FoxyController>() == null)
            return; // menus and other non-playable scenes

        if (FindAnyObjectByType<ShopUI>() != null)
            return;

        new GameObject("Shop UI").AddComponent<ShopUI>();
    }

    // ------------------------------------------------------------ state
    GameObject panel;
    Text shopTitle;
    readonly Image[] slotFrames = new Image[ShopInventory.ItemCount];
    readonly Image[] slotIcons = new Image[ShopInventory.ItemCount];
    readonly Button[] slotButtons = new Button[ShopInventory.ItemCount];
    readonly Text[] slotPriceLabels = new Text[ShopInventory.ItemCount];
    Text itemTitle;
    Text itemDescription;
    Image itemPreview;
    Text ownedLabel;
    Button buyButton;
    Text buyLabel;
    Text buyHint;
    Image buyHintGem;

    readonly Image[] hotFrames = new Image[ShopInventory.ItemCount];
    readonly Image[] hotIcons = new Image[ShopInventory.ItemCount];
    readonly Image[] hotTimers = new Image[ShopInventory.ItemCount];
    readonly Text[] hotCounts = new Text[ShopInventory.ItemCount];
    readonly Button[] hotButtons = new Button[ShopInventory.ItemCount];
    Sprite hotbarDisc, hotbarRing;

    static readonly float[] ItemDurations =
    {
        FoxyController.FlyDuration, FoxyController.FlipDuration, FoxyController.ShieldDuration, FoxyController.SwordDuration
    };

    static readonly Color[] TimerColors =
    {
        new Color32(255, 137, 132, 255), new Color32(155, 229, 132, 255),
        new Color32(152, 210, 255, 255), new Color32(255, 219, 126, 255)
    };

    FoxyController player;
    SkillDialog dialog;   // "Purchase successful!" and "Use <item>?"
    bool pausedLastFrame; // a window had the game paused last frame: the B that closed it must not open the shop
    float openedAt;       // the key that opened the shop must not also buy
    bool open;
    bool built;
    float previousTimeScale = 1f;
    int selected;

    void Awake()
    {
        player = FindAnyObjectByType<FoxyController>();
        theme = FindAnyObjectByType<StoryChapterFinish>()?.DialogTheme ?? default;
        dialog = gameObject.AddComponent<SkillDialog>();
        dialog.SetTheme(theme);
        Build();
        built = true;
        ShopInventory.Changed += RefreshAll;
        GameSession.Changed += RefreshAll;
        RefreshAll();
    }

    void OnDestroy()
    {
        ShopInventory.Changed -= RefreshAll;
        GameSession.Changed -= RefreshAll;
        DestroyHotbarSprite(hotbarDisc);
        DestroyHotbarSprite(hotbarRing);
    }

    // ------------------------------------------------------------ build
    void Build()
    {
        var font = LoadFont();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        gameObject.AddComponent<GraphicRaycaster>();

        if (EventSystem.current == null)
        {
            var events = new GameObject("Shop Event System");
            events.transform.SetParent(transform, false);
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();
        }

        AddCartButton();
        BuildHotbar(font);
        panel = BuildPanel(font);
        panel.SetActive(false);
    }

    /// Cart sits one HUD slot to the left of the gear; the gear itself is nudged left a little.
    void AddCartButton()
    {
        var gear = FindAnyObjectByType<LevelPauseMenu>()?.GearButton;
        if (gear == null)
            gear = FindGearButton();

        var gearRect = gear != null ? (RectTransform)gear.transform : null;
        var parent = gearRect != null ? gearRect.parent as RectTransform : null;
        if (parent == null)
            parent = FindHudCanvas();
        if (parent == null)
            parent = CreateFallbackCanvas();

        var scaler = parent.GetComponentInParent<CanvasScaler>();
        float units = scaler != null ? scaler.referenceResolution.y / GameHUD.ReferenceHeight : 1f;
        float cartSize = CartIconSize * units * (GameHUD.ReferenceHeight / 1080f);
        float centerY = -(GameHUD.TopInset + GameHUD.IconSize * 0.5f) * units;
        float centerX = -GameHUD.SideInset * units - (gearRect != null ? gearRect.rect.width : cartSize) * 0.5f;
        if (gearRect != null)
            PositionHudIcon(gearRect, centerX, centerY);

        var cart = MakeIconButton(parent, "Shop Cart", CartSprite, Vector2.zero, cartSize);
        KeyPrompt.AddBadge((RectTransform)cart.transform, "b");
        PositionHudIcon((RectTransform)cart.transform,
            centerX - (gearRect != null ? HudIconPitch * units : 0f), centerY);
        cart.onClick.AddListener(Toggle);
    }

    static void PositionHudIcon(RectTransform rect, float centerX, float centerY)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(centerX, centerY);
    }

    static Button FindGearButton()
    {
        foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (button.name == "Settings Gear")
                return button;
        return null;
    }

    static RectTransform FindHudCanvas()
    {
        foreach (var candidate in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (candidate.name == "HUD Canvas" && candidate.renderMode == RenderMode.ScreenSpaceOverlay)
                return (RectTransform)candidate.transform;
        return null;
    }

    static RectTransform CreateFallbackCanvas()
    {
        var go = new GameObject("Shop Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder - 1;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        return (RectTransform)go.transform;
    }

    void BuildHotbar(Font font)
    {
        hotbarDisc = MakeHotbarCircle(0f);
        hotbarRing = MakeHotbarCircle(0.82f);
        for (int i = 0; i < ShopInventory.ItemCount; i++)
        {
            int index = i;

            var root = NewRect("Hotbar " + i, transform);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            float offset = ((ShopInventory.ItemCount - 1) * 0.5f - i) * HotbarPitch;
            rect.anchoredPosition = new Vector2(HotbarLeftInset, offset);
            rect.sizeDelta = Vector2.one * HotbarIconSize;

            var button = root.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => UseFromHotbar(index));
            hotButtons[i] = button;

            var frame = NewRect("Frame", root.transform).AddComponent<Image>();
            frame.sprite = hotbarDisc;
            frame.alphaHitTestMinimumThreshold = 0.5f;
            Stretch(frame.rectTransform);
            button.targetGraphic = frame;
            hotFrames[i] = frame;

            var timer = NewRect("Effect Countdown", root.transform).AddComponent<Image>();
            timer.rectTransform.sizeDelta = Vector2.one * HotbarRingSize;
            timer.sprite = hotbarRing;
            timer.type = Image.Type.Filled;
            timer.fillMethod = Image.FillMethod.Radial360;
            timer.fillOrigin = (int)Image.Origin360.Top;
            timer.fillClockwise = false;
            timer.color = TimerColors[i];
            timer.raycastTarget = false;
            timer.enabled = false;
            hotTimers[i] = timer;

            var iconGo = NewRect("Icon", root.transform);
            var iconRect = (RectTransform)iconGo.transform;
            iconRect.sizeDelta = Vector2.one * (HotbarIconSize * 0.65f);
            var icon = iconGo.AddComponent<Image>();
            icon.sprite = LoadSprite(ItemSprites[i]);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            hotIcons[i] = icon;

            var count = MakeText(root.transform, "Count", "x0", 32, font, Color.white, TextAnchor.MiddleRight);
            count.rectTransform.anchorMin = count.rectTransform.anchorMax = new Vector2(1f, 0f);
            count.rectTransform.pivot = new Vector2(1f, 0.5f);
            count.rectTransform.anchoredPosition = new Vector2(1f, 4f);
            count.rectTransform.sizeDelta = new Vector2(64f, 32f);
            count.alignByGeometry = true;
            count.gameObject.AddComponent<Outline>().effectColor = new Color32(39, 27, 39, 255);
            count.gameObject.AddComponent<BitmapTextPixelScale>();
            hotCounts[i] = count;

            KeyPrompt.Add(rect, (i + 1).ToString(), Vector2.up, new Vector2(8f, -6f),
                new Vector2(0.5f, 0.5f), 3f, "slate");
        }
    }

    static Sprite MakeHotbarCircle(float innerRadius)
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[size * size];
        for (int row = 0; row < size; row++)
        for (int column = 0; column < size; column++)
        {
            float radius = new Vector2(column + 0.5f - size / 2f, row + 0.5f - size / 2f).magnitude;
            float coverage = Mathf.Clamp01(size / 2f - radius);
            if (innerRadius > 0f)
                coverage *= Mathf.Clamp01(radius - innerRadius * size / 2f);
            pixels[row * size + column] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
    }

    static void DestroyHotbarSprite(Sprite sprite)
    {
        if (sprite == null) return;
        Destroy(sprite.texture);
        Destroy(sprite);
    }

    // ------------------------------------------------------------ shop panel
    GameObject BuildPanel(Font font)
    {
        var root = NewRect("Shop Panel", transform);
        Stretch((RectTransform)root.transform);

        var dim = root.AddComponent<Image>();
        dim.color = new Color(0.054f, 0.035f, 0.043f, 0.72f);
        var dimButton = root.AddComponent<Button>();
        dimButton.transition = Selectable.Transition.None;
        dimButton.onClick.AddListener(Close);

        var windowGo = NewRect("Window", root.transform);
        var window = (RectTransform)windowGo.transform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(860f, 740f);

        var windowImage = windowGo.AddComponent<Image>();
        windowImage.sprite = LoadSprite(WindowSprite);
        windowImage.type = Image.Type.Sliced;

        shopTitle = MakeText(window, "Title", "SHOP", 144, font, theme.Ink, TextAnchor.MiddleCenter);
        shopTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
        shopTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
        shopTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
        shopTitle.rectTransform.anchoredPosition = new Vector2(0f, -10f);
        shopTitle.rectTransform.sizeDelta = new Vector2(-150f, 150f);
        shopTitle.gameObject.AddComponent<BitmapTextPixelScale>();

        // (The gem balance row was removed: the count now lives in the details panel.)

        var close = MakeIconButton(window, "Close", CloseSprite, new Vector2(-30f, -30f), 56f);   // clear of the frame
        close.onClick.AddListener(Close);
        KeyPrompt.AddBadge((RectTransform)close.transform, "x");   // X / Esc close the shop (Update)

        BuildSlots(window, font);
        BuildDetails(window, font);



        return root;
    }

    void BuildSlots(RectTransform window, Font font)
    {
        // Left column: the four items stacked vertically, starting below the gem balance.
        var gridGo = NewRect("Slots", window);
        var grid = (RectTransform)gridGo.transform;
        grid.anchorMin = grid.anchorMax = grid.pivot = new Vector2(0f, 1f);
        grid.anchoredPosition = new Vector2(56f, -176f);
        grid.sizeDelta = new Vector2(160f, 4f * 100f);

        var layout = gridGo.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(160f, 92f);
        layout.spacing = new Vector2(0f, 8f);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 1;
        layout.childAlignment = TextAnchor.UpperLeft;

        for (int i = 0; i < ShopInventory.ItemCount; i++)
        {
            int index = i;

            var slotGo = NewRect("Slot " + i, grid);
            var frame = slotGo.AddComponent<Image>();
            frame.sprite = LoadSprite(SlotSprite);
            frame.type = Image.Type.Sliced;
            slotFrames[i] = frame;

            var iconGo = NewRect("Icon", slotGo.transform);
            var icon = iconGo.AddComponent<Image>();
            icon.sprite = LoadSprite(ItemSprites[i]);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            icon.rectTransform.sizeDelta = new Vector2(64f, 64f);
            slotIcons[i] = icon;

            // Price row: gem icon on the left, number to its right (side by side, no overlap).
            var priceGo = NewRect("Price", slotGo.transform);
            var priceRect = (RectTransform)priceGo.transform;
            priceRect.anchorMin = priceRect.anchorMax = priceRect.pivot = new Vector2(0f, 0.5f);
            priceRect.anchoredPosition = new Vector2(86f, -2f);
            priceRect.sizeDelta = new Vector2(70f, 40f);

            var gemIcon = NewRect("Gem", priceGo.transform).AddComponent<Image>();
            gemIcon.sprite = LoadSprite(HudGemSprite);
            gemIcon.preserveAspect = true;
            gemIcon.raycastTarget = false;
            gemIcon.rectTransform.anchorMin = gemIcon.rectTransform.anchorMax = gemIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            gemIcon.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            gemIcon.rectTransform.sizeDelta = new Vector2(30f, 26f);

            var price = MakeText(priceGo.transform, "Value", "", 32, font, Ink, TextAnchor.MiddleLeft);
            price.rectTransform.anchorMin = price.rectTransform.anchorMax = price.rectTransform.pivot = new Vector2(0f, 0.5f);
            price.rectTransform.anchoredPosition = new Vector2(38f, -2f);
            price.rectTransform.sizeDelta = new Vector2(40f, 40f);
            price.horizontalOverflow = HorizontalWrapMode.Overflow;
            price.gameObject.AddComponent<BitmapTextPixelScale>();
            slotPriceLabels[i] = price;

            var button = slotGo.AddComponent<Button>();
            button.targetGraphic = frame;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(1f, 0.96f, 0.84f, 1f),
                pressedColor = new Color(0.9f, 0.84f, 0.7f, 1f),
                selectedColor = Color.white,
                disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.6f),
                colorMultiplier = 1f,
                fadeDuration = 0.1f,
            };
            button.onClick.AddListener(() => Select(index));
            slotButtons[i] = button;
        }
    }

    void BuildDetails(RectTransform window, Font font)
    {
        const float pad = 24f;   // inner padding between the frame and its contents

        var detailsGo = NewRect("Details", window);
        var details = (RectTransform)detailsGo.transform;
        details.anchorMin = new Vector2(0f, 0f);
        details.anchorMax = new Vector2(1f, 1f);
        details.offsetMin = new Vector2(292f, 24f);
        details.offsetMax = new Vector2(-40f, -176f);

        // Framed background for the whole details column.
        var detailsBg = detailsGo.AddComponent<Image>();
        detailsBg.sprite = LoadSprite(WindowSprite);
        detailsBg.type = Image.Type.Sliced;
        detailsBg.color = Color.white;
        detailsBg.raycastTarget = false;

        // Contents live inside a padded child so the Buy button never touches the border.
        var contentGo = NewRect("Content", details);
        var content = (RectTransform)contentGo.transform;
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.offsetMin = new Vector2(pad, pad);
        content.offsetMax = new Vector2(-pad, -pad);

        var previewGo = NewRect("Preview", content);
        var previewFrame = previewGo.AddComponent<Image>();
        previewFrame.sprite = LoadSprite(SlotSprite);
        previewFrame.type = Image.Type.Sliced;
        previewFrame.rectTransform.anchorMin = previewFrame.rectTransform.anchorMax =
            previewFrame.rectTransform.pivot = new Vector2(0.5f, 1f);
        previewFrame.rectTransform.anchoredPosition = Vector2.zero;
        previewFrame.rectTransform.sizeDelta = new Vector2(104f, 104f);

        var itemGo = NewRect("Item", previewGo.transform);
        itemPreview = itemGo.AddComponent<Image>();
        itemPreview.preserveAspect = true;
        itemPreview.raycastTarget = false;
        itemPreview.rectTransform.anchorMin = itemPreview.rectTransform.anchorMax =
            itemPreview.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        itemPreview.rectTransform.sizeDelta = new Vector2(76f, 76f);

        itemTitle = MakeText(content, "Name", "", 64, font, theme.Ink, TextAnchor.MiddleCenter);
        itemTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
        itemTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
        itemTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
        itemTitle.rectTransform.anchoredPosition = new Vector2(0f, -110f);
        itemTitle.rectTransform.sizeDelta = new Vector2(0f, 56f);
        itemTitle.gameObject.AddComponent<BitmapTextPixelScale>();

        ownedLabel = MakeText(content, "Owned", "", 32, font, theme.MutedInk, TextAnchor.MiddleCenter);
        ownedLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
        ownedLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        ownedLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
        ownedLabel.rectTransform.anchoredPosition = new Vector2(0f, -166f);
        ownedLabel.rectTransform.sizeDelta = new Vector2(0f, 34f);
        ownedLabel.gameObject.AddComponent<BitmapTextPixelScale>();

        itemDescription = MakeText(content, "Description", "", 32, font, theme.Ink, TextAnchor.UpperCenter);
        itemDescription.rectTransform.anchorMin = new Vector2(0f, 0f);
        itemDescription.rectTransform.anchorMax = new Vector2(1f, 1f);
        itemDescription.rectTransform.offsetMin = new Vector2(0f, 172f);
        itemDescription.rectTransform.offsetMax = new Vector2(0f, -216f);
        itemDescription.horizontalOverflow = HorizontalWrapMode.Wrap;
        itemDescription.verticalOverflow = VerticalWrapMode.Truncate;
        // Wrapped text must be re-laid-out on whole pixels or the lines go soft.
        var descriptionPixels = itemDescription.gameObject.AddComponent<BitmapTextPixelScale>();
        descriptionPixels.SetWrapAtPixelSize(true);

        buyButton = MakeTextButton(content, "Buy", "Buy", font);
        var buyRect = (RectTransform)buyButton.transform;
        buyRect.anchorMin = buyRect.anchorMax = new Vector2(0.5f, 0f);
        buyRect.pivot = new Vector2(0.5f, 0f);
        buyRect.anchoredPosition = new Vector2(0f, 24f);
        buyRect.sizeDelta = new Vector2(220f, 80f);
        buyButton.onClick.AddListener(BuySelected);
        ButtonKey.Confirm(buyButton);   // Space buys (Enter too, in Update)
        buyLabel = buyButton.GetComponentInChildren<Text>();

        buyHint = MakeText(content, "Buy Hint", "", 48, font, PaperDim, TextAnchor.MiddleCenter);
        buyHint.rectTransform.anchorMin = buyHint.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        buyHint.rectTransform.pivot = new Vector2(0.5f, 0f);
        buyHint.rectTransform.anchoredPosition = new Vector2(0f, 120f);
        buyHint.rectTransform.sizeDelta = new Vector2(0f, 50f);
        buyHint.horizontalOverflow = HorizontalWrapMode.Overflow;
        buyHint.alignByGeometry = true;
        buyHint.gameObject.AddComponent<BitmapTextPixelScale>();
        // The gem icon after the number ("You have: 79 [gem]"), placed by RefreshPanel.
        buyHintGem = NewRect("Gem", content).AddComponent<Image>();
        buyHintGem.sprite = LoadSprite(HudGemSprite);
        buyHintGem.preserveAspect = true;
        buyHintGem.raycastTarget = false;
        buyHintGem.rectTransform.anchorMin = buyHintGem.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        buyHintGem.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        buyHintGem.rectTransform.sizeDelta = new Vector2(45f, 39f);   // the slots' gem at the 48 pt text's scale
    }

    // ------------------------------------------------------------ behaviour
    void Update()
    {
        UpdateHotbarTimers();
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard == null) return;

        // B opens and closes the shop.
        if (keyboard.bKey.wasPressedThisFrame && !dialog.IsOpen)
        {
            if (open) Close();
            else if (!pausedLastFrame) Open();
            return;
        }

        if (!open)
        {
            // 1-4 (top row or numpad) use the hotbar item in that slot, the same as clicking it.
            if (keyboard.shiftKey.isPressed) return;   // Shift+1-4 is the skill test scenes' own switch
            for (int i = 0; i < ShopInventory.ItemCount; i++)
                if (keyboard[UnityEngine.InputSystem.Key.Digit1 + i].wasPressedThisFrame ||
                    keyboard[UnityEngine.InputSystem.Key.Numpad1 + i].wasPressedThisFrame)
                    UseFromHotbar(i);
            return;
        }

        // In the shop: Up / Down (or W / S) pick an item, Space (ButtonKey) or Enter buys it, X (or Esc) closes it.
        if (keyboard.escapeKey.wasPressedThisFrame || keyboard.xKey.wasPressedThisFrame)
        {
            Close();
            return;
        }
        if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
            Select((selected - 1 + ShopInventory.ItemCount) % ShopInventory.ItemCount);
        else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
            Select((selected + 1) % ShopInventory.ItemCount);
        else if ((keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) &&
                 Time.unscaledTime - openedAt > 0.15f && buyButton.interactable)
            BuySelected();
    }

    void UpdateHotbarTimers()
    {
        for (int index = 0; index < hotTimers.Length; index++)
        {
            float remaining = player == null ? 0f : player.SkillTimeLeft((ShopItem)index);
            hotTimers[index].enabled = remaining > 0f;
            hotTimers[index].fillAmount = remaining / ItemDurations[index];
        }
    }

    void LateUpdate() => pausedLastFrame = Time.timeScale <= 0f && !open;

    public void Toggle()
    {
        if (open) Close();
        else Open();
    }

    public void Open()
    {
        if (!built || open || Time.timeScale <= 0f)
            return;

        open = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        panel.SetActive(true);
        openedAt = Time.unscaledTime;
        RefreshAll();
        Select(0);
        // Keys are handled in Update (Up / Down, Enter, X); nothing selected, so Enter isn't also a click.
        EventSystem.current?.SetSelectedGameObject(null);
    }

    public void Close()
    {
        if (!open)
            return;

        open = false;
        panel.SetActive(false);
        Time.timeScale = previousTimeScale;
        EventSystem.current?.SetSelectedGameObject(null);
    }

    void Select(int index)
    {
        selected = Mathf.Clamp(index, 0, ShopInventory.ItemCount - 1);
        RefreshAll();
    }

    /// Buying: "Purchase successful!", then "Use now" (straight back to the game with the item on) or "Later"
    /// (back to the shop; the item waits in the hotbar under its number key).
    void BuySelected()
    {
        int slot = selected;
        if (!ShopInventory.TryBuy((ShopItem)slot))
        {
            RefreshAll();
            return;
        }
        RefreshAll();
        Close();
        dialog.ShowBought(slot, ItemNames[slot], LoadSprite(ItemSprites[slot], false),
            useNow: () => UseNow(slot),
            later: () => { Open(); Select(slot); });
    }

    /// Number key 1-4 or a click on a hotbar slot: if there is one, "Use <item>?" with what it does,
    /// Use (Y) / Cancel (X).
    void UseFromHotbar(int index)
    {
        if (open || dialog.IsOpen || Time.timeScale <= 0f || !CanUseItems())
            return;
        if (ShopInventory.Count((ShopItem)index) <= 0)
            return;

        dialog.ShowUse(index, ItemNames[index], ItemDescriptions[index], ShopInventory.Count((ShopItem)index),
            LoadSprite(ItemSprites[index], false), use: () => UseNow(index), cancel: null);
    }

    // Not while frozen (Shade's turn in 2 Players): the item would be spent on a Foxy who can't move.
    bool CanUseItems()
    {
        if (player == null)
            player = FindAnyObjectByType<FoxyController>();
        return player != null && !player.IsDead && !player.IsFrozen && !player.IsLandingFromFlip;
    }

    void UseNow(int index)
    {
        var item = (ShopItem)index;
        if (CanUseItems() && ShopInventory.TryUse(item))
            player.ActivatePowerUp(item);
    }

    void RefreshAll()
    {
        if (!built) return;

        RefreshHotbar();
        RefreshPanel();
    }

    void RefreshHotbar()
    {
        // Always visible, so the number keys keep their places: an empty slot (x0) is drawn faint so it
        // hides less of the level, and lights up as soon as the item is bought.
        for (int i = 0; i < ShopInventory.ItemCount; i++)
        {
            int count = ShopInventory.Count((ShopItem)i);
            bool has = count > 0;

            hotCounts[i].text = "x" + count;
            hotIcons[i].color = has ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            hotCounts[i].color = has ? Color.white : new Color32(215, 205, 194, 255);
            hotFrames[i].color = new Color32(49, 37, 51, has ? (byte)230 : (byte)145);
            hotButtons[i].interactable = has;
        }
    }

    void RefreshPanel()
    {
        if (panel == null) return;

        for (int i = 0; i < ShopInventory.ItemCount; i++)
        {
            var item = (ShopItem)i;

            slotFrames[i].sprite = LoadSprite(i == selected ? SlotSelectedSprite : SlotSprite);
            // Items are never dimmed; only the price turns red when it cannot be afforded.
            slotIcons[i].color = Color.white;
            slotPriceLabels[i].text = ShopInventory.Price(item).ToString();
            slotPriceLabels[i].color = ShopInventory.CanAfford(item) ? theme.Ink : new Color(0.72f, 0.25f, 0.22f, 1f);
        }

        var current = (ShopItem)selected;
        bool canBuy = ShopInventory.CanAfford(current);

        itemTitle.text = ItemNames[selected];
        itemDescription.text = ItemDescriptions[selected];
        itemPreview.sprite = LoadSprite(ItemSprites[selected]);
        ownedLabel.text = $"Owned: x{ShopInventory.Count(current)}";

        buyButton.interactable = canBuy;
        buyLabel.text = "Buy";
        buyLabel.color = canBuy ? theme.Ink : theme.MutedInk;

        // Wallet line just above the button: how many gems Foxy has right now, then the gem icon.
        buyHint.text = "You have: " + GameSession.Gems;
        buyHint.color = canBuy ? theme.MutedInk : new Color(0.72f, 0.25f, 0.22f, 1f);
        const float charWidth = 18f, gap = 10f;   // 48 pt monospace bitmap font: 6 font pixels x 3 units
        float textWidth = buyHint.text.Length * charWidth;
        float gemWidth = buyHintGem.rectTransform.sizeDelta.x;
        float left = -(textWidth + gap + gemWidth) * 0.5f;
        var at = buyHint.rectTransform.anchoredPosition;
        buyHint.rectTransform.anchoredPosition = new Vector2(left + textWidth * 0.5f, at.y);
        buyHint.rectTransform.sizeDelta = new Vector2(textWidth + 4f, buyHint.rectTransform.sizeDelta.y);
        buyHintGem.rectTransform.anchoredPosition = new Vector2(left + textWidth + gap + gemWidth * 0.5f,
            at.y + buyHint.rectTransform.sizeDelta.y * 0.5f);
    }

    // ------------------------------------------------------------ helpers
    static GameObject NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static Text MakeText(Transform parent, string name, string content, int size, Font font, Color color,
        TextAnchor alignment)
    {
        var go = NewRect(name, parent);
        var text = go.AddComponent<Text>();
        text.text = content;
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.supportRichText = false;
        return text;
    }

    Button MakeTextButton(Transform parent, string name, string label, Font font)
    {
        var go = NewRect(name, parent);
        var image = go.AddComponent<Image>();
        image.type = Image.Type.Sliced;

        var button = go.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = LoadSprite(ButtonHoverSprite),
            pressedSprite = LoadSprite(ButtonPressedSprite),
            disabledSprite = LoadSprite(ButtonDisabledSprite),
        };
        image.sprite = LoadSprite(ButtonNormalSprite);

        var text = MakeText(go.transform, "Label", label, 48, font, theme.Ink, TextAnchor.MiddleCenter);
        text.alignByGeometry = true;   // centred on the letters (the bitmap font has no ascent)
        Stretch(text.rectTransform);
        text.gameObject.AddComponent<BitmapTextPixelScale>();

        return button;
    }

    Button MakeIconButton(Transform parent, string name, string spriteName, Vector2 position, float size = 64f)
    {
        var go = NewRect(name, parent);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(size, size);

        var image = go.AddComponent<Image>();
        image.sprite = LoadSprite(spriteName);
        image.preserveAspect = true;

        var button = go.AddComponent<Button>();
        button.targetGraphic = image;

        return button;
    }
}
