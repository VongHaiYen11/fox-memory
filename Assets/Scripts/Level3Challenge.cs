using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class Level3Challenge : ChapterChallengeDialog
{
    private const string Passcode = "the little prince";
    private const int HintPrice = 10;
    private const string PasscodeHint = "The name of the book";
    private const string EndingTrack = "somewhere only we know";   // Resources/Audio/Music
    private const float EndingTrackStart = 119f;                    // 1:59 into the song
    private const float EndingSeconds = 15f;                         // the ending picture's slow zoom
    private const float EndingZoom = 1.12f;
    private static readonly string[] Memories =
    {
        "You become responsible, forever, for what you have tamed",
        "Wheat is useless to me. Fields of wheat brings back no memories for me. And that's sad. But you have hair the color of gold. And that would be wonderful once you've tamed me. The wheat is golden, it will remind me of you.",
        "If, for example, you came at four o'clock in the afternoon, then at three o'clock I shall begin to be happy.",
        "It is only with the heart that one can see rightly; what is essential is invisible to the eye."
    };

    private FoxyController player;
    private int memoriesShown;
    private bool boughtHint;

    private void Awake() => player = FindAnyObjectByType<FoxyController>();

    private void LateUpdate()
    {
        if (player != null && !player.IsDead && memoriesShown < GameSession.PuzzlePieces &&
            memoriesShown < Memories.Length && TryOpen("Level 3 Memory"))
            ShowMemories(Close);
    }

    internal void Open(Action onComplete)
    {
        if (HelperDialog.IsOpen || !TryOpen("Level 3 Challenge"))
            return;

        ShowMemories(() =>
        {
            if (GameSession.PuzzlePieces < RequiredPieces)
            {
                Close();
                HelperDialog.Show(string.Format(HelperScript.NotYet, GameSession.PuzzlePieces, RequiredPieces));
            }
            else
                ShowPasscode(onComplete);
        });
    }

    private void ShowMemories(Action next)
    {
        if (memoriesShown >= GameSession.PuzzlePieces || memoriesShown >= Memories.Length)
        {
            next();
            return;
        }

        ShowSpeech(Memories[memoriesShown++], () => ShowMemories(next));
    }

    private void ShowPasscode(Action onComplete)
    {
        NewPage("Wheat Passcode");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 1160, 736).rectTransform;
        Label(panel, "Title", "The Golden Wheat", 96, 0, 266, 1010, 116);
        Label(panel, "Passcode Story",
            "The fox once walked past the wheat without a thought. Now its golden color reminds him of a friend who tamed him. Even when the friend is far away, the wind in the wheat brings him back.",
            48, 0, 116, 944, 184);
        Label(panel, "Passcode Question", "Who does the fox remember?", 48, 0, -32, 880, 68);
        var input = AddPasscodeField(panel);
        AddHintButton(panel, 430, -111, () => ShowPasscodeHint(onComplete));
        var feedback = Label(panel, "Passcode Feedback", "", 32, 0, -180, 840, 52);
        feedback.color = new Color32(158, 60, 51, 255);
        // The passcode box takes Space and X as letters: here Enter unlocks (typing's own Enter) and Esc goes back.
        ButtonKey.Add(MakeButton(panel, "Back to the trail", "Back", 48, -197, -261, 260, 68, Close), "esc", true,
            Key.Escape);
        ButtonKey.Add(MakeButton(panel, "Submit Passcode", "Unlock", 48, 142, -261, 326, 68, Check), "enter", true);
        input.onEndEdit.AddListener(_ =>
        {
            var keyboard = Keyboard.current;
            if (!input.wasCanceled && keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                Check();
        });
        EventSystem.current?.SetSelectedGameObject(input.gameObject);
        input.ActivateInputField();

        void Check()
        {
            // Spaces and capitals don't matter: "the little prince", "TheLittlePrince", "THE LITTLE PRINCE"...
            string NoSpaces(string text) => string.Concat(text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            if (string.Equals(NoSpaces(input.text), NoSpaces(Passcode), StringComparison.OrdinalIgnoreCase))
            {
                // Helper congratulates Foxy (the ending song starts with it), then the ending picture.
                Close();
                GameAudio.PlayTrack(EndingTrack, EndingTrackStart);
                HelperDialog.Show(HelperScript.Chapter3Ending, () =>
                {
                    if (TryOpen("Golden Wheat Ending"))
                        ShowEnding(onComplete);
                });
            }
            else
            {
                feedback.text = "That's not the passcode. Try again.";
                input.ActivateInputField();
            }
        }
    }

    private InputField AddPasscodeField(RectTransform parent)
    {
        var events = EventSystem.current;
        var module = events?.currentInputModule ?? events?.GetComponent<BaseInputModule>();
        if (module != null && module.inputOverride == null)
            module.inputOverride = module.gameObject.AddComponent<StoryKeyboardInput>();

        var frame = Frame(parent, "Passcode Input", "slot_cream_normal", 0, -111, 760, 74);
        frame.raycastTarget = true;
        var typed = Label(frame.transform, "Typed Passcode", "", 48, 0, 0, 700, 56, TextAnchor.MiddleLeft);
        typed.horizontalOverflow = HorizontalWrapMode.Overflow;
        var placeholder = Label(frame.transform, "Passcode Placeholder", "Enter the passcode...", 48,
            0, 0, 700, 56, TextAnchor.MiddleLeft);
        placeholder.color = MutedInk;

        var input = frame.gameObject.AddComponent<InputField>();
        input.targetGraphic = frame;
        input.transition = Selectable.Transition.None;
        input.textComponent = typed;
        input.placeholder = placeholder;
        input.lineType = InputField.LineType.SingleLine;
        input.characterLimit = 40;
        input.customCaretColor = true;
        input.caretColor = Ink;
        return input;
    }

    /// Red "?" beside the passcode box: opens the paid passcode hint.
    private void AddHintButton(RectTransform panel, float x, float y, Action onClick)
    {
        var image = Rect("Passcode Hint", panel, x, y, 72, 72).gameObject.AddComponent<Image>();
        image.sprite = LoadSprite("btn_question_berry_normal");
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = LoadSprite("btn_question_berry_hover"),
            pressedSprite = LoadSprite("btn_question_berry_pressed"),
            selectedSprite = LoadSprite("btn_question_berry_hover")
        };
        button.onClick.AddListener(() => onClick());
    }

    /// The passcode hint, locked until bought with gems (same page as Chapter 1's paid picture hint).
    private void ShowPasscodeHint(Action onComplete)
    {
        NewPage("Passcode Hint");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 960, 640).rectTransform;
        Action back = () => ShowPasscode(onComplete);
        CloseKey(MakeButton(panel, "Close", "X", 32, 424, 260, 56, 52, back));
        Label(panel, "Title", "Passcode hint", 80, 0, 232, 760, 100);
        if (boughtHint)
        {
            Label(panel, "Hint Text", PasscodeHint, 96, 0, 40, 800, 220);
            var ok = MakeButton(panel, "Got it", "Got it", 48, 0, -240, 260, 74, back);
            ButtonKey.Confirm(ok);
            EventSystem.current?.SetSelectedGameObject(ok.gameObject);
            return;
        }

        AddLockedHint(panel, HintPrice, () =>
        {
            if (!boughtHint && GameSession.TrySpendGems(HintPrice))
                boughtHint = true;
            ShowPasscodeHint(onComplete);
        }, back);
    }

    /// The ending picture over the whole screen, fading in and slowly zooming in for EndingSeconds while the song
    /// plays; then a ">" appears and Enter / Space / a click ends the journey.
    private void ShowEnding(Action onComplete)
    {
        NewPage("Golden Wheat Ending");
        var black = page.gameObject.AddComponent<Image>();
        black.color = Color.black;

        var art = Rect("The Little Prince and the Fox", page, 0, 0, 1920, 1080).gameObject.AddComponent<RawImage>();
        art.texture = Resources.Load<Texture2D>(Art + "golden_wheat_ending");
        art.raycastTarget = false;
        var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;   // covers the screen, any shape
        fitter.aspectRatio = art.texture != null ? (float)art.texture.width / art.texture.height : 16f / 9f;

        var next = Rect("Next", page, 0, 0, 56, 63).gameObject.AddComponent<Image>();
        var nextRect = next.rectTransform;
        nextRect.anchorMin = nextRect.anchorMax = nextRect.pivot = new Vector2(1f, 0f);
        nextRect.anchoredPosition = new Vector2(-56f, 48f);
        next.sprite = LoadSprite("icon_play");
        var nextButton = next.gameObject.AddComponent<Button>();
        nextButton.transition = Selectable.Transition.None;
        nextButton.navigation = new Navigation { mode = Navigation.Mode.None };
        bool clicked = false;
        nextButton.onClick.AddListener(() => clicked = true);
        next.gameObject.SetActive(false);

        StartCoroutine(Play());

        IEnumerator Play()
        {
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < EndingSeconds)
            {
                float t = (Time.unscaledTime - start) / EndingSeconds;
                art.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, EndingZoom, Mathf.SmoothStep(0f, 1f, t));
                art.color = new Color(1f, 1f, 1f, Mathf.Clamp01((Time.unscaledTime - start) / 2.5f));
                yield return null;
            }
            art.rectTransform.localScale = Vector3.one * EndingZoom;
            art.color = Color.white;

            next.gameObject.SetActive(true);
            var tint = Ink;
            while (true)
            {
                tint.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
                next.color = tint;
                var keyboard = Keyboard.current;
                if (clicked || (keyboard != null && (keyboard.enterKey.wasPressedThisFrame ||
                                                     keyboard.numpadEnterKey.wasPressedThisFrame ||
                                                     keyboard.spaceKey.wasPressedThisFrame ||
                                                     keyboard.rightArrowKey.wasPressedThisFrame)))
                    break;
                yield return null;
            }

            GameAudio.FadeOutMusic();
            Close();
            onComplete?.Invoke();
        }
    }
}
