using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public abstract class ChapterChallengeDialog : MonoBehaviour
{
    protected const int RequiredPieces = GameSession.PiecesPerLevel;
    protected const string Art = "ShopUI/";
    protected Color Ink => theme.Ink;
    protected Color MutedInk => theme.MutedInk;
    private StoryDialogTheme theme;
    protected RectTransform page;
    private RectTransform overlay;
    private Font font;
    protected Font DialogFont => font ??= Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    private float previousTimeScale;

    internal void SetTheme(StoryDialogTheme value) => theme = value;

    protected bool TryOpen(string title)
    {
        if (overlay != null || Time.timeScale <= 0f)
            return false;

        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        overlay = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
        SceneManager.MoveGameObjectToScene(overlay.gameObject, gameObject.scene);
        var canvas = overlay.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 330;
        var scaler = overlay.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        overlay.gameObject.AddComponent<GraphicRaycaster>();
        EnsureEventSystem();

        var dim = Stretch("Dim", overlay).gameObject.AddComponent<Image>();
        dim.color = new Color(0.054f, 0.035f, 0.043f, 0.74f);
        return true;
    }

    protected void EnsureEventSystem()
    {
        if (EventSystem.current != null)
            return;

        var events = new GameObject("Challenge Event System");
        SceneManager.MoveGameObjectToScene(events, gameObject.scene);
        events.AddComponent<EventSystem>();
        events.AddComponent<InputSystemUIInputModule>();
    }

    /// A story line (book quotes, the fox's memories, the rose's lesson), told by Helper, the moon, in its wood
    /// window above this dialog's dim; next runs once the player moves on.
    protected void ShowSpeech(string message, Action next)
    {
        NewPage("Speech");   // only the dim stays behind the moon's window
        HelperDialog.Show(message, next);
    }

    protected void NewPage(string name)
    {
        EventSystem.current?.SetSelectedGameObject(null);
        if (page != null)
        {
            page.gameObject.SetActive(false);
            Destroy(page.gameObject);
        }
        page = Stretch(name, overlay);
    }


    protected void Close()
    {
        if (overlay == null)
            return;

        EventSystem.current?.SetSelectedGameObject(null);
        overlay.gameObject.SetActive(false);
        Destroy(overlay.gameObject);
        overlay = null;
        Time.timeScale = previousTimeScale;
    }

    protected virtual void OnDestroy() => Close();

    protected Sprite LoadSprite(string name) => theme.Load(name);

    protected static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static RectTransform Stretch(string name, Transform parent)
    {
        var rect = Rect(name, parent, 0, 0, 0, 0);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    protected Image Frame(Transform parent, string name, string sprite, float x, float y, float width, float height)
    {
        var image = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
        image.sprite = LoadSprite(sprite);
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        return image;
    }

    protected Text Label(Transform parent, string name, string value, int size, float x, float y, float width, float height,
        TextAnchor align = TextAnchor.MiddleCenter)
    {
        var label = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = DialogFont;
        label.fontSize = size;
        label.alignment = align;
        label.text = value;
        label.color = Ink;
        label.raycastTarget = false;
        label.supportRichText = false;
        label.gameObject.AddComponent<BitmapTextPixelScale>().SetWrapAtPixelSize(true);
        return label;
    }

    /// The "this hint is locked" page body (Chapter 1's paid picture hint, Chapter 3's passcode hint): price, the
    /// player's gems, a Buy button with the gem icon (greyed out when they can't afford it) and Close.
    /// buy runs when Buy is pressed; it should spend the gems and show the hint.
    protected void AddLockedHint(RectTransform panel, int price, Action buy, Action close)
    {
        bool canAfford = GameSession.Gems >= price;
        Label(panel, "Locked Text", $"This hint is locked.\nUnlock it for {price} gems.", 48, 0, 110, 800, 130);
        var balance = Label(panel, "Gem Balance", $"You have: {GameSession.Gems} gems", 48, 0, 0, 700, 60);
        if (!canAfford)
            balance.color = MutedInk;
        var buyButton = MakeButton(panel, "Buy Hint", $"Buy hint: {price}", 48, 0, -120, 340, 74, buy);
        var gem = Rect("Gem", buyButton.transform, 128, 0, 36, 36).gameObject.AddComponent<Image>();
        gem.sprite = LoadSprite("icon_gem");
        gem.preserveAspect = true;
        gem.raycastTarget = false;
        ((RectTransform)buyButton.transform.Find("Label")).anchoredPosition = new Vector2(-20, 0);
        buyButton.interactable = canAfford;
        if (!canAfford)
            Label(panel, "Not Enough Gems", "Not enough gems", 32, 0, -186, 600, 44).color = MutedInk;
        ButtonKey.Back(MakeButton(panel, "Later", "Close", 32, 0, -254, 220, 56, close));
        ButtonKey.Confirm(buyButton);
        if (canAfford)
            EventSystem.current?.SetSelectedGameObject(buyButton.gameObject);
    }

    /// The small "X" close button in a window's corner: X (or Esc) presses it. Its label already shows the key,
    /// so it gets no badge.
    protected static Button CloseKey(Button button)
    {
        ButtonKey.Add(button, null, false, UnityEngine.InputSystem.Key.X, UnityEngine.InputSystem.Key.Escape);
        return button;
    }

    /// A kit text button. color picks the kit colour: "cream" follows the chapter's theme (wood / mint / cream)
    /// unless exactColor is set; other colours are used as they are. Every colour but cream gets light text.
    protected Button MakeButton(Transform parent, string name, string title, int size, float x, float y, float width,
        float height, Action onClick = null, string color = "cream", bool exactColor = false)
    {
        Sprite Sprite(string state) => exactColor
            ? Resources.Load<Sprite>(Art + $"button_{color}_{state}")
            : LoadSprite($"button_{color}_{state}");
        var image = Frame(parent, name, $"button_{color}_normal", x, y, width, height);
        image.sprite = Sprite("normal");
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Sprite("hover"),
            pressedSprite = Sprite("pressed"),
            selectedSprite = Sprite("hover"),
            disabledSprite = Sprite("disabled")
        };
        if (onClick != null)
            button.onClick.AddListener(() => onClick());
        // Centred on the letters: the bitmap font has no ascent, so plain middle alignment sits high in the button.
        var label = Label(image.transform, "Label", title, size, 0, 0, width - 16, height - 8);
        label.alignByGeometry = true;
        if (color != "cream")
            label.color = new Color32(255, 246, 221, 255);   // light text on the darker kit colours
        return button;
    }
}
