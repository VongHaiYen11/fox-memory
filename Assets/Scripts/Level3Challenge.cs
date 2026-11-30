using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class Level3Challenge : ChapterChallengeDialog
{
    private const string Passcode = "the little prince";
    private static readonly string[] Memories =
    {
        "You become responsible, forever, for what you have tamed",
        "Wheat is useless to me. Fields of wheat brings back no memories for me. And that's sad. But you have hair the color of gold. And that would be wonderful once you've tamed me. The wheat is golden, it will remind me of you.",
        "If, for example, you came at four o'clock in the afternoon, then at three o'clock I shall begin to be happy.",
        "It is only with the heart that one can see rightly; what is essential is invisible to the eye."
    };

    private FoxyController player;
    private int memoriesShown;

    private void Awake() => player = FindAnyObjectByType<FoxyController>();

    private void LateUpdate()
    {
        if (player != null && !player.IsDead && memoriesShown < GameSession.PuzzlePieces &&
            memoriesShown < Memories.Length && TryOpen("Level 3 Memory"))
            ShowMemories(Close);
    }

    internal void Open(Action onComplete)
    {
        if (!TryOpen("Level 3 Challenge"))
            return;

        ShowMemories(() =>
        {
            if (GameSession.PuzzlePieces < RequiredPieces)
                ShowSpeech($"Collect all {RequiredPieces} puzzle pieces to unlock the challenge. You have {GameSession.PuzzlePieces}/{RequiredPieces}.", Close);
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
        var feedback = Label(panel, "Passcode Feedback", "", 32, 0, -180, 840, 52);
        feedback.color = new Color32(158, 60, 51, 255);
        MakeButton(panel, "Back to the trail", "Back", 48, -197, -261, 260, 68, Close);
        MakeButton(panel, "Submit Passcode", "Unlock", 48, 142, -261, 326, 68, Check);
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
            string normalized = string.Join(" ", input.text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            if (string.Equals(normalized, Passcode, StringComparison.OrdinalIgnoreCase))
                ShowEnding(onComplete);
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

    private void ShowEnding(Action onComplete)
    {
        NewPage("Golden Wheat Ending");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 1360, 850).rectTransform;
        Label(panel, "Title", "The Fox Remembers", 96, 0, 332, 1200, 112);
        var art = Rect("The Little Prince and the Fox", panel, 0, 32, 1170, 485).gameObject.AddComponent<RawImage>();
        art.texture = Resources.Load<Texture2D>(Art + "golden_wheat_ending");
        art.uvRect = new Rect(0, 0, 1f, 0.737f);
        art.raycastTarget = false;
        var finish = MakeButton(panel, "Finish Story", "Finish story", 48, 0, -327, 360, 78, () =>
        {
            Close();
            onComplete?.Invoke();
        });
        EventSystem.current?.SetSelectedGameObject(finish.gameObject);
    }
}
