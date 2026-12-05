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

    protected void ShowSpeech(string message, Action next)
    {
        NewPage("Speech");
        var clickArea = page.gameObject.AddComponent<Image>();
        clickArea.color = Color.clear;
        var click = page.gameObject.AddComponent<Button>();
        click.targetGraphic = clickArea;
        click.transition = Selectable.Transition.None;

        // Tall enough for 5 lines at size 48 (about 55 characters per line), the longest chapter quote.
        var bubble = Frame(page, "Speech Bubble", "bubble_cream_left", 0, -206, 1120, 330).rectTransform;
        var speech = Label(bubble, "Speech Text", "", 48, 0, 38, 992, 196, TextAnchor.UpperLeft);
        speech.supportRichText = true;
        var instruction = Label(bubble, "Speech Instruction", "Tap to reveal", 32, 0, -110, 992, 42,
            TextAnchor.MiddleRight);
        bool fullyShown = false;
        Coroutine typing = StartCoroutine(TypeMessage());
        click.onClick.AddListener(() =>
        {
            if (fullyShown)
                next();
            else
            {
                StopCoroutine(typing);
                Reveal();
            }
        });
        EventSystem.current?.SetSelectedGameObject(click.gameObject);

        IEnumerator TypeMessage()
        {
            float start = Time.unscaledTime;
            int previousCount = -1;
            while (true)
            {
                int count = Mathf.FloorToInt((Time.unscaledTime - start) * 42f);
                if (count >= message.Length)
                    break;
                if (count != previousCount)
                {
                    speech.text = message.Substring(0, count) + "<color=#00000000>" + message.Substring(count) + "</color>";
                    previousCount = count;
                }
                yield return null;
            }
            Reveal();
        }

        void Reveal()
        {
            typing = null;
            fullyShown = true;
            speech.text = message;
            instruction.text = "Tap to continue";
        }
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

    protected Button MakeButton(Transform parent, string name, string title, int size, float x, float y, float width,
        float height, Action onClick = null)
    {
        var image = Frame(parent, name, "button_cream_normal", x, y, width, height);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = LoadSprite("button_cream_hover"),
            pressedSprite = LoadSprite("button_cream_pressed"),
            selectedSprite = LoadSprite("button_cream_hover"),
            disabledSprite = LoadSprite("button_cream_disabled")
        };
        if (onClick != null)
            button.onClick.AddListener(() => onClick());
        // Centred on the letters: the bitmap font has no ascent, so plain middle alignment sits high in the button.
        Label(image.transform, "Label", title, size, 0, 0, width - 16, height - 8).alignByGeometry = true;
        return button;
    }
}
