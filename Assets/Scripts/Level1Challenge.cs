using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class Level1Challenge : MonoBehaviour
{
    internal const int RequiredPieces = 4;
    private const int HintPrice = 5;
    private const string Art = "ShopUI/";
    private const string FirstSpeech = "My drawing was not a picture of a hat. It was a picture of a boa constrictor digesting an elephant";
    private const string SecondSpeech = "Grown-ups never understand anything by themselves, and it is tiresome for children to be always and forever explaining things to them";
    private static readonly string[] SignNames = { "sign", "sign - hilltop", "sign - danger ahead" };
    private static readonly string[] Hints =
    {
        "It is not something you wear.",
        "One animal is hidden inside the other.",
        "The animal inside has a trunk."
    };
    private static readonly string[] Answers = { "Boa", "Elephant", "Hat", "Box", "Sheep" };
    private static readonly Color Ink = new Color32(66, 38, 34, 255);
    private static readonly Color Muted = new Color32(119, 88, 73, 255);
    private static readonly Color Selected = new Color32(179, 224, 159, 255);

    private readonly bool[] found = new bool[Hints.Length];
    private readonly GameObject[] markers = new GameObject[Hints.Length];
    private readonly HashSet<int> choices = new HashSet<int>();
    private readonly Image[] answerFrames = new Image[Answers.Length];
    private RectTransform overlay;
    private RectTransform page;
    private Font font;
    private Texture2D drawing;
    private Button submit;
    private Text feedback;
    private float previousTimeScale;
    private Coroutine typing;
    private Action complete;

    internal void PlaceHints()
    {
        var icon = LoadSprite("icon_question");
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var sign in root.GetComponentsInChildren<Transform>())
            {
                int index = Array.IndexOf(SignNames, sign.name);
                if (index < 0 || markers[index] != null)
                    continue;

                var marker = new GameObject("Challenge Hint " + (index + 1));
                marker.transform.SetParent(transform, false);
                marker.transform.position = sign.position + Vector3.up * 1.6f;
                var hitbox = marker.AddComponent<BoxCollider2D>();
                hitbox.isTrigger = true;
                hitbox.size = new Vector2(2.2f, 3.2f);
                var sprite = marker.AddComponent<SpriteRenderer>();
                sprite.sprite = icon;
                sprite.sortingOrder = 35;
                if (icon != null)
                    marker.transform.localScale = Vector3.one * (0.58f / icon.bounds.size.x);
                hitbox.size /= marker.transform.localScale.x;
                marker.AddComponent<Level1ChallengeHint>().Initialize(this, index);
                markers[index] = marker;
            }
        }
    }

    internal void DiscoverHint(int index)
    {
        found[index] = true;
        if (markers[index] != null)
            markers[index].SetActive(false);
    }

    internal void Open(Action onComplete)
    {
        if (overlay != null)
            return;

        complete = onComplete;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        font = Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        drawing = Resources.Load<Texture2D>(Art + "level1_drawing");
        overlay = new GameObject("Level 1 Challenge", typeof(RectTransform)).GetComponent<RectTransform>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(overlay.gameObject, gameObject.scene);
        var canvas = overlay.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 330;
        var scaler = overlay.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        overlay.gameObject.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
        {
            var events = new GameObject("Challenge Event System");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(events, gameObject.scene);
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();
        }

        var dim = Stretch("Dim", overlay).gameObject.AddComponent<Image>();
        dim.color = new Color(0.054f, 0.035f, 0.043f, 0.74f);
        choices.Clear();
        if (GameSession.PuzzlePieces < RequiredPieces)
            ShowSpeech($"Collect all {RequiredPieces} puzzle pieces to unlock the challenge. You have {GameSession.PuzzlePieces}/{RequiredPieces}.", Close);
        else
            ShowQuestion();
    }

    private void ShowQuestion()
    {
        NewPage("Challenge Question");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 1320, 816).rectTransform;
        Label(panel, "Title", "Challenge", 96, 0, 340, 840, 108);
        MakeButton(panel, "Close", "X", 32, 604, 350, 56, 52, Close);

        var divider = Rect("Divider", panel, 31, -15, 3, 610).gameObject.AddComponent<Image>();
        divider.color = new Color32(199, 178, 153, 255);
        divider.raycastTarget = false;

        Label(panel, "Question", "What do you think this drawing is about?", 48, -320, 243, 600, 80);
        ShowDrawing(panel, -320, 83, 580, 215, true);
        BuildHints(panel);

        Label(panel, "Instructions", "Select two answers", 48, 330, 245, 520, 64);
        for (int index = 0; index < Answers.Length; index++)
        {
            int answer = index;
            var button = MakeButton(panel, Answers[index], Answers[index], 48,
                330, 162 - 70 * index, 434, 60, () => ToggleAnswer(answer));
            answerFrames[index] = (Image)button.targetGraphic;
        }

        feedback = Label(panel, "Answer Feedback", "", 32, 330, -195, 516, 56);
        submit = MakeButton(panel, "Check Answer", "Check answer", 48, 330, -280, 374, 76, CheckAnswer);
        RefreshChoices();
    }

    private void BuildHints(RectTransform panel)
    {
        var hintPanel = Frame(panel, "Hint Panel", "slot_cream_normal", -320, -187, 600, 290).rectTransform;
        var title = Label(hintPanel, "Hint Title", "", 48, 0, 110, 540, 54);
        var rows = new Text[Hints.Length];
        for (int index = 0; index < Hints.Length; index++)
        {
            rows[index] = Label(hintPanel, "Hint " + (index + 1), "", 32,
                0, 57 - 49 * index, 532, 46, TextAnchor.MiddleLeft);
        }

        var balance = Label(hintPanel, "Gem Balance", "", 32, -145, -109, 270, 50);
        var buy = MakeButton(hintPanel, "Buy Hint", $"Buy hint: {HintPrice}", 32, 142, -109, 246, 54);
        buy.onClick.AddListener(BuyHint);
        var gem = Rect("Gem", buy.transform, 82, 0, 30, 30).gameObject.AddComponent<Image>();
        gem.sprite = LoadSprite("icon_gem");
        gem.preserveAspect = true;
        gem.raycastTarget = false;
        ((RectTransform)buy.transform.Find("Label")).anchoredPosition = new Vector2(-16, 0);
        Refresh();

        void Refresh()
        {
            int count = 0;
            for (int index = 0; index < found.Length; index++)
            {
                if (found[index]) count++;
                rows[index].text = $"{index + 1}. " + (found[index] ? Hints[index] : "Not found yet");
                rows[index].color = found[index] ? Ink : Muted;
            }
            title.text = $"Hints ({count}/{Hints.Length})";
            balance.text = $"You have: {GameSession.Gems} gems";
            buy.interactable = count < Hints.Length && GameSession.Gems >= HintPrice;
        }

        void BuyHint()
        {
            int index = Array.IndexOf(found, false);
            if (index >= 0 && GameSession.TrySpendGems(HintPrice))
                DiscoverHint(index);
            Refresh();
        }
    }

    private void ToggleAnswer(int answer)
    {
        if (!choices.Remove(answer))
        {
            if (choices.Count == 2)
                return;
            choices.Add(answer);
        }
        feedback.text = "";
        RefreshChoices();
    }

    private void RefreshChoices()
    {
        for (int index = 0; index < answerFrames.Length; index++)
        {
            bool selected = choices.Contains(index);
            answerFrames[index].color = selected ? Selected : Color.white;
            answerFrames[index].GetComponent<Button>().interactable = selected || choices.Count < 2;
        }
        submit.interactable = choices.Count == 2;
    }

    private void CheckAnswer()
    {
        if (choices.Count != 2)
            return;

        if (!choices.Contains(0) || !choices.Contains(1))
        {
            feedback.text = "Not quite. Try another pair!";
            choices.Clear();
            RefreshChoices();
            return;
        }

        NewPage("Correct Answer");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 960, 810).rectTransform;
        Label(panel, "Title", "You guessed right!", 80, 0, 334, 840, 102);
        ShowDrawing(panel, 0, 22, 780, 524, false);
        var next = MakeButton(panel, "Continue", "Continue", 48, 0, -326, 310, 74, () =>
            ShowSpeech(FirstSpeech, () => ShowSpeech(SecondSpeech, Finish)));
        EventSystem.current?.SetSelectedGameObject(next.gameObject);
    }

    private void ShowSpeech(string message, Action next)
    {
        NewPage("Speech");
        var clickArea = page.gameObject.AddComponent<Image>();
        clickArea.color = Color.clear;
        var click = page.gameObject.AddComponent<Button>();
        click.targetGraphic = clickArea;
        click.transition = Selectable.Transition.None;

        var bubble = Frame(page, "Speech Bubble", "bubble_cream_left", 0, -232, 1120, 272).rectTransform;
        var speech = Label(bubble, "Speech Text", "", 48, 0, 27, 992, 146, TextAnchor.UpperLeft);
        speech.supportRichText = true;
        var instruction = Label(bubble, "Speech Instruction", "Tap to reveal", 32, 0, -81, 992, 42,
            TextAnchor.MiddleRight);
        bool fullyShown = false;
        typing = StartCoroutine(TypeMessage());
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

    private void ShowDrawing(RectTransform parent, float x, float y, float width, float height, bool topHalf)
    {
        var mat = Rect("Drawing Border", parent, x, y, width + 12, height + 12).gameObject.AddComponent<Image>();
        mat.color = new Color32(177, 149, 114, 255);
        mat.raycastTarget = false;
        if (drawing == null)
            return;

        float aspect = (float)drawing.width / drawing.height * (topHalf ? 2f : 1f);
        float imageWidth = Mathf.Min(width, height * aspect);
        var art = Rect("Drawing", mat.transform, 0, 0, imageWidth, imageWidth / aspect).gameObject.AddComponent<RawImage>();
        art.texture = drawing;
        art.uvRect = topHalf ? new Rect(0, 0.5f, 1, 0.5f) : new Rect(0, 0, 1, 1);
        art.raycastTarget = false;
    }

    private void NewPage(string name)
    {
        EventSystem.current?.SetSelectedGameObject(null);
        if (page != null)
        {
            page.gameObject.SetActive(false);
            Destroy(page.gameObject);
        }
        page = Stretch(name, overlay);
    }

    private void Finish()
    {
        var onComplete = complete;
        Close();
        onComplete?.Invoke();
    }

    private void Close()
    {
        if (overlay == null)
            return;

        EventSystem.current?.SetSelectedGameObject(null);
        overlay.gameObject.SetActive(false);
        Destroy(overlay.gameObject);
        overlay = null;
        complete = null;
        Time.timeScale = previousTimeScale;
    }

    private void OnDestroy() => Close();

    private static Sprite LoadSprite(string name) => Resources.Load<Sprite>(Art + name);

    private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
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

    private static Image Frame(Transform parent, string name, string sprite, float x, float y, float width, float height)
    {
        var image = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
        image.sprite = LoadSprite(sprite);
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        return image;
    }

    private Text Label(Transform parent, string name, string value, int size, float x, float y, float width, float height,
        TextAnchor align = TextAnchor.MiddleCenter)
    {
        var label = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.alignment = align;
        label.text = value;
        label.color = Ink;
        label.raycastTarget = false;
        label.supportRichText = false;
        label.gameObject.AddComponent<BitmapTextPixelScale>().SetWrapAtPixelSize(true);
        return label;
    }

    private Button MakeButton(Transform parent, string name, string title, int size, float x, float y, float width,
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
        Label(image.transform, "Label", title, size, 0, 0, width - 16, height - 8);
        return button;
    }
}
