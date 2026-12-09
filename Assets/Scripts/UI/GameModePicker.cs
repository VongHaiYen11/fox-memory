using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GameModePicker : MonoBehaviour
{
    [Serializable]
    private sealed class Mode
    {
        public string title;
        public string description;
        public string scenePath;
        public Sprite photo;
    }

    [Serializable]
    private sealed class LevelPreview
    {
        public string title;
        public string description;
        public Sprite photo;
        public Sprite lockedPhoto;
        public string scenePath;
    }

    [SerializeField] private CanvasGroup menuButtons;
    [SerializeField] private Button menuPlayButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button startButton;
    [SerializeField] private Text modeTitle;
    [SerializeField] private Text modeDescription;
    [SerializeField] private Text startLabel;
    [SerializeField] private Mode[] modes;
    [SerializeField] private GameObject storyPreview;
    [SerializeField] private Image previewPhoto;
    [SerializeField] private GameObject photoPlaceholder;
    [SerializeField] private Text previewTitle;
    [SerializeField] private Text previewDescription;
    [SerializeField] private Image previewCard;
    [SerializeField] private Button previousChapterButton;
    [SerializeField] private Button nextChapterButton;
    [SerializeField] private LevelPreview[] storyLevels;

    private int selectedIndex;
    private int previewIndex;
    private int playLabelSize;
    private bool hasOpened;

    [Header("2 Players (Story only)")]
    [Tooltip("Made by Fox Memory > 2 Players > Add Menu Controls. Move, resize and restyle freely; keep the " +
             "button and the seconds box inside this row (the row is hidden for Endless Run). " +
             "Left empty, the game builds a default row when the menu opens.")]
    [SerializeField] private GameObject twoPlayerRow;
    [SerializeField] private Button twoPlayerButton;
    [SerializeField] private Text twoPlayerLabel;
    [Tooltip("Optional: shows the kit's slate toggle switch (toggle_slate_on / _off) for the 2 Players state.")]
    [SerializeField] private Image twoPlayerSwitch;
    [SerializeField] private InputField secondsField;
    // Plain label: the slate switch beside it shows On / Off.
    private const string TwoPlayerText = "2 Players";

    private bool twoPlayerWired;
    private RectTransform wallet;
    private Text walletText;
    private Button introButton;
    private GameObject twoPlayerGuide;
    private CanvasGroup modePanelInput;
    private Button guideHelpButton;
    private Button guideNext, guidePrevious;
    private Image guidePortrait;
    private Text guideRole, guideDescription, guidePageLabel;
    private const string IntroText = "Watch intro";
    private bool keysAdded;

    public bool HasTwoPlayerControls => twoPlayerRow != null;

    public void Show()
    {
        if (!hasOpened && storyLevels.Length > 0)
        {
            previewIndex = Mathf.Min(StoryProgress.LatestUnlocked, storyLevels.Length) - 1;
            hasOpened = true;
        }
        menuButtons.interactable = false;
        gameObject.SetActive(true);
        // Centred on the letters: the bitmap font has no ascent, so plain middle alignment sits high (beside the
        // < > buttons for the title).
        modeTitle.alignByGeometry = true;
        previewTitle.alignByGeometry = true;
        if (twoPlayerRow == null)
            CreateTwoPlayerControls();
        WireTwoPlayerControls();
        ShowWallet();
        if (introButton == null)
            CreateIntroButton();
        if (!keysAdded)
        {
            // The app-wide keys: Space starts the selected mode, X goes back to the menu. No key prompts in this
            // window (the user's choice): the keys just work.
            keysAdded = true;
            ButtonKey.Add(startButton, null, false, UnityEngine.InputSystem.Key.Space);
            foreach (var button in GetComponentsInChildren<Button>(true))
                if (button.name == "Back to Menu")
                    ButtonKey.Add(button, null, false, UnityEngine.InputSystem.Key.X, UnityEngine.InputSystem.Key.Escape);
        }
        Refresh();
        EventSystem.current?.SetSelectedGameObject(
            startButton.interactable ? startButton.gameObject : nextButton.gameObject);
    }

    public void Close()
    {
        CloseTwoPlayerGuide();
        gameObject.SetActive(false);
        menuButtons.interactable = true;
        EventSystem.current?.SetSelectedGameObject(menuPlayButton.gameObject);
    }

    public void ShowLeaderboard()
    {
        if (!menuButtons.interactable)
            return;

        var canvas = menuButtons.GetComponentInParent<Canvas>();
        if (canvas == null)
            return;

        var previousSelection = EventSystem.current?.currentSelectedGameObject;
        menuButtons.interactable = false;
        EndlessLeaderboardPanel.Show(canvas.transform, () =>
        {
            menuButtons.interactable = true;
            EventSystem.current?.SetSelectedGameObject(previousSelection);
        });
    }

    public void Previous() => Move(-1);
    public void Next() => Move(1);
    public void PreviousLevel() => MovePreview(-1);
    public void NextLevel() => MovePreview(1);

    public void StartSelected()
    {
        int buildIndex = GetSelectedBuildIndex();
        if (buildIndex >= 0)
            SceneManager.LoadScene(buildIndex);
    }

    private void Move(int direction)
    {
        selectedIndex = (selectedIndex + direction + modes.Length) % modes.Length;
        Refresh();
    }

    private void Refresh()
    {
        var mode = modes[selectedIndex];
        modeTitle.text = mode.title;
        modeDescription.text = mode.description;
        if (playLabelSize == 0)
            playLabelSize = startLabel.fontSize;
        bool showPreview = IsStory || mode.photo != null;
        if (twoPlayerRow != null)
            twoPlayerRow.SetActive(IsStory);
        storyPreview.SetActive(showPreview);
        previousChapterButton.gameObject.SetActive(IsStory);
        nextChapterButton.gameObject.SetActive(IsStory);
        var previewRect = (RectTransform)storyPreview.transform;
        float columnCenter = showPreview ? 1f - (previewRect.anchorMin.x + previewRect.anchorMax.x) / 2f : 0.5f;
        CenterColumn((RectTransform)modeTitle.transform.parent, columnCenter);
        if (IsStory)
            RefreshPreview();
        else
        {
            if (showPreview)
            {
                previewTitle.text = $"Best distance: {EndlessRun.BestDistanceMeters} m";
                previewDescription.text = "Set a new record before you run out of blood.";
                UpdatePreviewPhoto(mode.photo, false);
            }
            RefreshPlayButton();
        }
    }

    private static void CenterColumn(RectTransform rect, float center)
    {
        float halfWidth = (rect.anchorMax.x - rect.anchorMin.x) / 2f;
        rect.anchorMin = new Vector2(center - halfWidth, rect.anchorMin.y);
        rect.anchorMax = new Vector2(center + halfWidth, rect.anchorMax.y);
    }

    private void MovePreview(int direction)
    {
        if (!IsStory)
            return;

        previewIndex = (previewIndex + direction + storyLevels.Length) % storyLevels.Length;
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        var level = storyLevels[previewIndex];
        bool locked = !StoryProgress.IsUnlocked(previewIndex + 1);
        previewTitle.text = level.title;
        previewDescription.text = level.description;
        UpdatePreviewPhoto(locked ? level.lockedPhoto : level.photo, locked);
        RefreshPlayButton();
    }

    private void UpdatePreviewPhoto(Sprite photo, bool locked)
    {
        previewCard.color = locked ? new Color32(213, 213, 213, 255) : new Color32(255, 248, 226, 255);
        previewPhoto.sprite = photo;
        previewPhoto.enabled = photo != null;
        photoPlaceholder.SetActive(photo == null);
    }

    private bool IsStory => selectedIndex == 0 && storyLevels.Length > 0;

    private void RefreshPlayButton()
    {
        bool available = GetSelectedBuildIndex() >= 0;
        startButton.interactable = available;
        startLabel.text = available ? "Play"
            : IsStory ? "Locked" : "Coming Soon";
        startLabel.fontSize = available ? playLabelSize : Mathf.Min(48, playLabelSize);
    }

    // ------------------------------------------------------------------ two players
    private void ToggleTwoPlayer()
    {
        TwoPlayerSettings.Enabled = !TwoPlayerSettings.Enabled;
        RefreshTwoPlayer();
        RefreshPlayButton();
    }

    /// Hooks up the 2P controls (whether they were placed in the scene or just built), once.
    private void WireTwoPlayerControls()
    {
        if (twoPlayerWired)
            return;
        twoPlayerWired = true;
        if (twoPlayerButton != null)
            twoPlayerButton.onClick.AddListener(ToggleTwoPlayer);
        if (secondsField != null)
            secondsField.onEndEdit.AddListener(SetTurnSeconds);
        AddTwoPlayerHelp();
        RefreshTwoPlayer();
    }

    private void AddTwoPlayerHelp()
    {
        var row = (RectTransform)twoPlayerRow.transform;
        var toggle = (RectTransform)twoPlayerButton.transform;
        toggle.anchorMax = new Vector2(0.59f, toggle.anchorMax.y);
        if (secondsField != null)
        {
            var seconds = (RectTransform)secondsField.transform;
            seconds.anchorMin = new Vector2(0.73f, seconds.anchorMin.y);
        }

        guideHelpButton = GuideButton(row, "2 Players Help", "btn_question_berry", "", new Vector2(0.65f, 0.5f),
            Vector2.zero, new Vector2(44f, 44f), ShowTwoPlayerGuide);
    }

    private void ShowTwoPlayerGuide()
    {
        if (twoPlayerGuide == null) BuildTwoPlayerGuide();
        modePanelInput.interactable = false;
        twoPlayerGuide.SetActive(true);
        twoPlayerGuide.transform.SetAsLastSibling();
        SetGuidePage(false);
    }

    private void CloseTwoPlayerGuide()
    {
        if (twoPlayerGuide == null || !twoPlayerGuide.activeSelf) return;
        twoPlayerGuide.SetActive(false);
        modePanelInput.interactable = true;
        EventSystem.current?.SetSelectedGameObject(guideHelpButton.gameObject);
    }

    private void BuildTwoPlayerGuide()
    {
        var modePanel = modeTitle.transform.parent.parent;
        modePanelInput = modePanel.GetComponent<CanvasGroup>();
        if (modePanelInput == null) modePanelInput = modePanel.gameObject.AddComponent<CanvasGroup>();
        var backdrop = NewImage("2 Players Guide", (RectTransform)transform, null, Vector2.zero, Vector2.one);
        backdrop.color = new Color(0.13f, 0.09f, 0.09f, 0.66f);
        twoPlayerGuide = backdrop.gameObject;

        var panel = NewImage("Guide Panel", backdrop.rectTransform, null, new Vector2(0.25f, 0.22f), new Vector2(0.75f, 0.78f));
        panel.sprite = Resources.Load<Sprite>("ShopUI/window_cream");
        panel.type = Image.Type.Sliced;
        var rect = panel.rectTransform;
        GuideLabel(rect, "Heading", "2 Players", 64, 0.78f, 0.96f);
        guideRole = GuideLabel(rect, "Role", "", 56, 0.6f, 0.77f);
        guidePortrait = NewImage("Portrait", rect, null, new Vector2(0.08f, 0.29f), new Vector2(0.28f, 0.58f));
        guidePortrait.preserveAspect = true;
        guidePortrait.raycastTarget = false;
        guideDescription = GuideLabel(rect, "Description", "", 48, 0.28f, 0.59f);
        guideDescription.rectTransform.anchorMin = new Vector2(0.32f, 0.23f);
        guideDescription.rectTransform.anchorMax = new Vector2(0.92f, 0.61f);
        guideDescription.alignment = TextAnchor.MiddleLeft;
        guideDescription.horizontalOverflow = HorizontalWrapMode.Wrap;
        guideDescription.gameObject.GetComponent<BitmapTextPixelScale>().SetWrapAtPixelSize(true);
        guidePageLabel = GuideLabel(rect, "Page", "", 32, 0.05f, 0.21f);

        var close = GuideButton(rect, "Close Guide", "btn_close_wood", "", Vector2.one,
            new Vector2(-48f, -48f), new Vector2(54f, 54f), CloseTwoPlayerGuide);
        ButtonKey.Add(close, null, false, UnityEngine.InputSystem.Key.X, UnityEngine.InputSystem.Key.Escape);
        guidePrevious = GuideButton(rect, "Previous Role", "button_wood", "Back", new Vector2(0.2f, 0.13f),
            Vector2.zero, new Vector2(145f, 60f), () => SetGuidePage(false));
        guideNext = GuideButton(rect, "Next Role", "button_wood", "Next", new Vector2(0.8f, 0.13f),
            Vector2.zero, new Vector2(145f, 60f), () => SetGuidePage(true));
        // The arrows turn pages (Update), so they must not also move the UI selection between these buttons.
        foreach (var button in new[] { close, guidePrevious, guideNext })
            button.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    // Left / Right (or A / D) turn the 2 Players guide's pages, like the in-level controls guide.
    private void Update()
    {
        if (twoPlayerGuide == null || !twoPlayerGuide.activeSelf) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;
        if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) SetGuidePage(false);
        else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) SetGuidePage(true);
    }

    private void SetGuidePage(bool shade)
    {
        guideRole.text = shade ? "Player 2: Shade" : "Player 1: Foxy";
        guideRole.color = shade ? new Color32(112, 58, 176, 255) : new Color32(166, 75, 22, 255);
        guidePortrait.sprite = Resources.Load<Sprite>(shade ? "Characters/avatar_shade" : "Characters/avatar_foxy");
        guideDescription.text = shade
            ? "Fly ahead and spend energy to set traps while Foxy waits. You win if Foxy runs out of blood before finishing the chapter."
            : "Take turns on the same keyboard. On your turn, dodge Shade's traps, collect puzzle pieces and finish the chapter to win.";
        guidePageLabel.text = shade ? "2 / 2" : "1 / 2";
        guidePrevious.gameObject.SetActive(shade);
        guideNext.gameObject.SetActive(!shade);
        EventSystem.current?.SetSelectedGameObject((shade ? guidePrevious : guideNext).gameObject);
    }

    private Text GuideLabel(RectTransform parent, string title, string copy, int size, float bottom, float top)
    {
        var label = NewText(title, parent, size, TextAnchor.MiddleCenter);
        label.rectTransform.anchorMin = new Vector2(0.06f, bottom);
        label.rectTransform.anchorMax = new Vector2(0.94f, top);
        label.text = copy;
        label.gameObject.AddComponent<BitmapTextPixelScale>();
        return label;
    }

    private Button GuideButton(RectTransform parent, string title, string art, string caption, Vector2 anchor,
        Vector2 position, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        var image = NewImage(title, parent, null, anchor, anchor);
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        image.sprite = Resources.Load<Sprite>("ShopUI/" + art + "_normal");
        if (caption.Length > 0)
        {
            image.type = Image.Type.Sliced;
            var label = GuideLabel(image.rectTransform, "Label", caption, 32, 0f, 1f);
            label.color = new Color32(255, 246, 221, 255);
        }
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Resources.Load<Sprite>("ShopUI/" + art + "_hover"),
            pressedSprite = Resources.Load<Sprite>("ShopUI/" + art + "_pressed"),
        };
        button.onClick.AddListener(onClick);
        return button;
    }

    private void RefreshTwoPlayer()
    {
        bool on = TwoPlayerSettings.Enabled;
        if (twoPlayerLabel != null)
            twoPlayerLabel.text = TwoPlayerText;
        if (twoPlayerSwitch != null)
            twoPlayerSwitch.sprite = Resources.Load<Sprite>(on ? "ShopUI/toggle_slate_on" : "ShopUI/toggle_slate_off");
        if (secondsField != null)
        {
            secondsField.gameObject.SetActive(on);
            secondsField.SetTextWithoutNotify(TwoPlayerSettings.TurnSeconds.ToString());
        }
    }

    /// The player's gems, inside the picker beside the close button.
    private void ShowWallet()
    {
        if (wallet == null)
        {
            var frame = new GameObject("Gem Wallet", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rt = frame.rectTransform;
            wallet = rt;
            var panel = modeTitle.transform.parent.parent;
            var close = panel.Find("Close") as RectTransform;
            rt.SetParent(panel, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
            rt.sizeDelta = new Vector2(198f, 60f);
            rt.anchoredPosition = close != null
                ? close.anchoredPosition - new Vector2(close.rect.width + 16f, (close.rect.height - rt.sizeDelta.y) * 0.5f)
                : new Vector2(-100f, -22f);
            frame.sprite = Resources.Load<Sprite>("ShopUI/counter_frame_berry");
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1f;   // 3 canvas units per kit pixel
            frame.raycastTarget = false;

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.rectTransform.SetParent(rt, false);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            icon.rectTransform.sizeDelta = new Vector2(42f, 42f);
            icon.sprite = Resources.Load<Sprite>("ShopUI/icon_gem");
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            walletText = new GameObject("Count", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            var tr = walletText.rectTransform;
            tr.SetParent(rt, false);
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(66f, 6f);
            tr.offsetMax = new Vector2(-12f, -6f);
            walletText.font = startLabel.font;
            walletText.fontSize = 64;
            walletText.alignment = TextAnchor.MiddleLeft;
            walletText.alignByGeometry = true;
            walletText.horizontalOverflow = HorizontalWrapMode.Overflow;
            walletText.color = new Color32(90, 28, 56, 255);
            walletText.raycastTarget = false;
            walletText.gameObject.AddComponent<BitmapTextPixelScale>();
        }
        walletText.text = GameSession.Gems.ToString();
    }

    /// "Watch intro": the kit's cream play button in the picker's top-left corner (mirroring the close button in
    /// the top-right), replaying the opening cinematic.
    private void CreateIntroButton()
    {
        var close = transform.Find("Mode Picker Panel/Close") as RectTransform;
        var panel = close != null ? (RectTransform)close.parent : (RectTransform)modeTitle.transform.parent.parent;

        var image = new GameObject("Watch Intro", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = image.rectTransform;
        rt.SetParent(panel, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = close != null ? new Vector2(-close.anchoredPosition.x, close.anchoredPosition.y) : new Vector2(20f, -20f);
        rt.sizeDelta = close != null ? close.sizeDelta : new Vector2(64f, 64f);
        image.sprite = Resources.Load<Sprite>("ShopUI/btn_play_cream_normal");

        introButton = image.gameObject.AddComponent<Button>();
        introButton.targetGraphic = image;
        introButton.navigation = new Navigation { mode = Navigation.Mode.None };
        introButton.transition = Selectable.Transition.SpriteSwap;
        introButton.spriteState = new SpriteState
        {
            highlightedSprite = Resources.Load<Sprite>("ShopUI/btn_play_cream_hover"),
            pressedSprite = Resources.Load<Sprite>("ShopUI/btn_play_cream_pressed"),
        };
        introButton.onClick.AddListener(OpeningCinematic.PlayFromMenu);

        // The label is part of the button, so clicking the words works too.
        var label = NewText("Label", rt, modeDescription.fontSize, TextAnchor.MiddleLeft);
        label.rectTransform.anchorMin = new Vector2(1f, 0f);
        label.rectTransform.anchorMax = new Vector2(1f, 1f);
        label.rectTransform.pivot = new Vector2(0f, 0.5f);
        label.rectTransform.sizeDelta = new Vector2(320f, 0f);
        label.rectTransform.anchoredPosition = new Vector2(14f, 0f);
        label.color = modeDescription.color;
        label.raycastTarget = true;
        label.text = IntroText;
        label.gameObject.AddComponent<BitmapTextPixelScale>();
    }

    private void SetTurnSeconds(string text)
    {
        if (int.TryParse(text, out int seconds))
            TwoPlayerSettings.TurnSeconds = seconds;
        secondsField.SetTextWithoutNotify(TwoPlayerSettings.TurnSeconds.ToString());
    }

    /// Builds the default "2 Players" button and "seconds per turn" box under the mode description, styled
    /// like the Play button. Called at runtime when none were placed, and by the editor command
    /// Fox Memory > 2 Players > Add Menu Controls (which saves them in the scene so they can be moved).
    public GameObject CreateTwoPlayerControls()
    {
        var card = (RectTransform)modeTitle.transform.parent;
        var startImage = startButton.GetComponent<Image>();
        int fontSize = Mathf.Max(16, modeDescription.fontSize);

        twoPlayerRow = new GameObject("Two Player Row", typeof(RectTransform));
        var row = (RectTransform)twoPlayerRow.transform;
        row.SetParent(card, false);
        row.anchorMin = new Vector2(0.08f, 0.025f);
        row.anchorMax = new Vector2(0.92f, 0.175f);
        row.offsetMin = row.offsetMax = Vector2.zero;

        // Toggle: plain "2 Players" text (no button background) and the kit's slate switch beside it.
        // The whole area stays clickable through an invisible image.
        var toggle = NewImage("Two Player Toggle", row, null, new Vector2(0f, 0f), new Vector2(0.64f, 1f));
        toggle.color = Color.clear;
        twoPlayerButton = toggle.gameObject.AddComponent<Button>();
        twoPlayerButton.targetGraphic = toggle;
        twoPlayerButton.transition = Selectable.Transition.None;
        twoPlayerLabel = NewText("Label", toggle.rectTransform, fontSize, TextAnchor.MiddleRight);
        twoPlayerLabel.color = modeDescription.color;
        twoPlayerLabel.rectTransform.anchorMax = new Vector2(0.66f, 1f);
        twoPlayerSwitch = NewImage("Switch", toggle.rectTransform, null, new Vector2(0.69f, 0.18f), new Vector2(0.98f, 0.82f));
        twoPlayerSwitch.preserveAspect = true;
        twoPlayerSwitch.raycastTarget = false;
        twoPlayerSwitch.sprite = Resources.Load<Sprite>(
            TwoPlayerSettings.Enabled ? "ShopUI/toggle_slate_on" : "ShopUI/toggle_slate_off");

        // Seconds per turn
        var fieldImage = NewImage("Turn Seconds", row, startImage, new Vector2(0.68f, 0f), new Vector2(1f, 1f));
        secondsField = fieldImage.gameObject.AddComponent<InputField>();
        secondsField.targetGraphic = fieldImage;
        secondsField.contentType = InputField.ContentType.IntegerNumber;
        secondsField.characterLimit = 2;
        // "23" right-aligned up to the middle and "s" straight after it, so the number, its text cursor and
        // the unit read as one word ("23s") instead of sitting at opposite ends of the box.
        float half = fontSize * 0.25f;
        var value = NewText("Text", fieldImage.rectTransform, fontSize, TextAnchor.MiddleRight);
        value.supportRichText = false;
        value.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        value.rectTransform.offsetMax = new Vector2(half, 0f);
        secondsField.textComponent = value;
        var suffix = NewText("Suffix", fieldImage.rectTransform, fontSize, TextAnchor.MiddleLeft);
        suffix.text = "s";
        suffix.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        suffix.rectTransform.offsetMin = new Vector2(half + 2f, 0f);

        twoPlayerLabel.text = TwoPlayerText;
        secondsField.text = TwoPlayerSettings.TurnSeconds.ToString();
        return twoPlayerRow;
    }

    private static Image NewImage(string name, RectTransform parent, Image style, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = go.GetComponent<Image>();
        if (style != null)
        {
            image.sprite = style.sprite;
            image.type = style.type;
            image.pixelsPerUnitMultiplier = style.pixelsPerUnitMultiplier;
        }
        return image;
    }

    private Text NewText(string name, RectTransform parent, int fontSize, TextAnchor alignment)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        var rect = text.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        text.font = startLabel.font;
        text.fontSize = fontSize;
        text.color = startLabel.color;
        text.alignment = alignment;
        // Centre on the glyphs themselves: the bitmap font has no ascent, so plain middle alignment sits high
        // next to the switch and inside the seconds box.
        text.alignByGeometry = true;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private int GetSelectedBuildIndex()
    {
        if (IsStory && !StoryProgress.IsUnlocked(previewIndex + 1))
            return -1;

        string path = IsStory ? storyLevels[previewIndex].scenePath : modes[selectedIndex].scenePath;
        return string.IsNullOrEmpty(path) ? -1 : SceneUtility.GetBuildIndexByScenePath(path);
    }
}
