using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class Level1Challenge : ChapterChallengeDialog
{
    private const int HintPrice = 5;
    private const string FirstSpeech = "My drawing was not a picture of a hat. It was a picture of a boa constrictor digesting an elephant";
    private const string SecondSpeech = "Grown-ups never understand anything by themselves, and it is tiresome for children to be always and forever explaining things to them";
    // One "?" hint per sign. The first ones hold the free text hints below (same order);
    // the hilltop sign holds the paid picture hint.
    private static readonly string[] SignNames = { "sign", "sign - danger ahead", "sign - hilltop" };
    private static readonly string[] Hints = { "Animal", "Imagination" };
    private const int PictureHint = 2;
    private static readonly string[] Answers = { "Boa", "Elephant", "Hat", "Box", "Sheep" };
    private static readonly Color Muted = new Color32(119, 88, 73, 255);
    private static readonly Color Selected = new Color32(179, 224, 159, 255);

    private readonly bool[] found = new bool[Hints.Length];
    private readonly GameObject[] markers = new GameObject[SignNames.Length];
    private readonly HashSet<int> choices = new HashSet<int>();
    private readonly Image[] answerFrames = new Image[Answers.Length];
    private Texture2D[] answerIcons;
    private bool boughtHint;
    private Texture2D drawing;
    private Button submit;
    private Text feedback;
    private Button search;
    private Action complete;

    // Lock + "Open hint" button shown above a hint sign while Foxy stands next to it.
    private int nearHint = -1;
    private RectTransform promptCanvas;
    private RectTransform prompt;
    private Image promptLock;
    private Sprite lockedSprite, unlockedSprite;

    internal void PlaceHints()
    {
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var sign in root.GetComponentsInChildren<Transform>())
            {
                int index = Array.IndexOf(SignNames, sign.name);
                if (index < 0 || markers[index] != null)
                    continue;

                // An invisible trigger around the sign; the Open hint button floats above its top.
                var renderer = sign.GetComponentInChildren<Renderer>();
                var bounds = renderer != null ? renderer.bounds : new Bounds(sign.position + Vector3.up * 0.5f, Vector3.one);
                var marker = new GameObject("Challenge Hint " + (index + 1));
                marker.transform.position = new Vector3(bounds.center.x, bounds.max.y, 0f);
                var hitbox = marker.AddComponent<BoxCollider2D>();
                hitbox.isTrigger = true;
                hitbox.size = new Vector2(Mathf.Max(2.6f, bounds.size.x + 1.4f), 3.2f);
                hitbox.offset = new Vector2(0f, bounds.min.y - bounds.max.y + 1.6f);
                marker.AddComponent<Level1ChallengeHint>().Initialize(this, index);
                markers[index] = marker;
            }
        }
        BuildPrompt();
    }

    private bool IsUnlocked(int index) => index == PictureHint ? boughtHint : found[index];

    internal void EnterHint(int index) => nearHint = index;

    internal void ExitHint(int index)
    {
        if (nearHint == index)
            nearHint = -1;
    }

    private void BuildPrompt()
    {
        lockedSprite = MakeLockSprite(false);
        unlockedSprite = MakeLockSprite(true);

        var root = new GameObject("Hint Prompt", typeof(RectTransform));
        SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 320;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root.AddComponent<GraphicRaycaster>();
        promptCanvas = (RectTransform)root.transform;

        prompt = Frame(promptCanvas, "Lock Prompt", "slot_cream_normal", 0, 0, 390, 92).rectTransform;
        prompt.anchorMin = prompt.anchorMax = new Vector2(0.5f, 0.5f);
        prompt.pivot = new Vector2(0.5f, 0f);
        promptLock = Rect("Lock", prompt, -146, 0, 48, 56).gameObject.AddComponent<Image>();
        promptLock.preserveAspect = true;
        promptLock.raycastTarget = false;
        MakeButton(prompt, "Open hint", "Open hint", 32, -14, 0, 180, 62, () => OpenHint(nearHint));
        // Small night Space key: reminds the player that Space opens the hint.
        var space = Rect("Space Key", prompt, 132, 0, 74, 28).gameObject.AddComponent<Image>();
        space.sprite = Resources.Load<Sprite>("ShopUI/key_space_night");
        space.preserveAspect = true;
        space.raycastTarget = false;
        prompt.gameObject.SetActive(false);
    }

    private bool pausedLastFrame;

    private void LateUpdate()
    {
        if (prompt == null)
            return;
        // The Space that just closed a dialog ("Got it") must not reopen the hint in the same frame.
        bool justResumed = pausedLastFrame && Time.timeScale > 0f;
        pausedLastFrame = Time.timeScale <= 0f;

        // In 2 Players, only while Foxy is playing (Space also starts a turn on the handover screen).
        var match = TwoPlayerMatch.Active;
        bool foxyCanAct = match == null || match.Phase == TwoPlayerPhase.FoxyTurn;
        bool show = nearHint >= 0 && markers[nearHint] != null && Time.timeScale > 0f && foxyCanAct;
        if (prompt.gameObject.activeSelf != show)
        {
            prompt.gameObject.SetActive(show);
            if (show)
                EnsureEventSystem();
        }
        if (!show)
            return;

        promptLock.sprite = IsUnlocked(nearHint) ? unlockedSprite : lockedSprite;
        var cam = Camera.main;
        if (cam != null)
        {
            Vector2 screen = cam.WorldToScreenPoint(markers[nearHint].transform.position + Vector3.up * 0.3f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(promptCanvas, screen, null, out var local);
            prompt.anchoredPosition = local;
        }

        if (!justResumed && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            OpenHint(nearHint);
    }

    private void OpenHint(int index)
    {
        if (index < 0 || !TryOpen("Level 1 Hint"))
            return;

        drawing ??= Resources.Load<Texture2D>(Art + "level1_drawing");
        if (index != PictureHint)
            found[index] = true;
        ShowHint(index);
    }

    private void ShowHint(int index)
    {
        NewPage("Hint");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 960, 640).rectTransform;
        MakeButton(panel, "Close", "X", 32, 424, 260, 56, 52, Close);
        bool paid = index == PictureHint;
        Label(panel, "Title", paid ? "Picture hint" : $"Hint {index + 1}", 80, 0, 232, 760, 100);

        if (!paid || boughtHint)
        {
            if (paid)
            {
                Label(panel, "Hint Text", "Here is part of the drawing.", 48, 0, 160, 800, 60);
                ShowPictureHint(panel, 0, -38, 386, 290);
            }
            else
            {
                Label(panel, "Hint Text", Hints[index], 96, 0, 40, 800, 220);
            }
            var ok = MakeButton(panel, "Got it", "Got it", 48, 0, -240, 260, 74, Close);
            EventSystem.current?.SetSelectedGameObject(ok.gameObject);
            return;
        }

        bool canAfford = GameSession.Gems >= HintPrice;
        Label(panel, "Locked Text", $"This hint is locked.\nUnlock it for {HintPrice} gems.", 48, 0, 110, 800, 130);
        var balance = Label(panel, "Gem Balance", $"You have: {GameSession.Gems} gems", 48, 0, 0, 700, 60);
        if (!canAfford)
            balance.color = MutedInk;
        var buy = MakeButton(panel, "Buy Hint", $"Buy hint: {HintPrice}", 48, 0, -120, 340, 74, () =>
        {
            if (!boughtHint && GameSession.TrySpendGems(HintPrice))
                boughtHint = true;
            ShowHint(index);
        });
        var gem = Rect("Gem", buy.transform, 128, 0, 36, 36).gameObject.AddComponent<Image>();
        gem.sprite = LoadSprite("icon_gem");
        gem.preserveAspect = true;
        gem.raycastTarget = false;
        ((RectTransform)buy.transform.Find("Label")).anchoredPosition = new Vector2(-20, 0);
        buy.interactable = canAfford;
        if (!canAfford)
            Label(panel, "Not Enough Gems", "Not enough gems", 32, 0, -186, 600, 44).color = MutedInk;
        MakeButton(panel, "Later", "Close", 32, 0, -254, 220, 56, Close);
        if (canAfford)
            EventSystem.current?.SetSelectedGameObject(buy.gameObject);
    }

    // Small pixel-art padlock drawn in code (the UI pack has no lock icon).
    private static Sprite MakeLockSprite(bool open)
    {
        const int width = 12, height = 14;
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        var body = new Color32(222, 168, 66, 255);
        var edge = new Color32(115, 72, 38, 255);
        var shackle = new Color32(140, 140, 150, 255);
        void Set(int x, int y, Color32 c) => pixels[y * width + x] = c;

        for (int y = 0; y <= 7; y++)
            for (int x = 1; x <= 10; x++)
                Set(x, y, x == 1 || x == 10 || y == 0 || y == 7 ? edge : body);
        Set(5, 4, edge); Set(6, 4, edge); Set(5, 3, edge); Set(6, 3, edge); Set(5, 2, edge); Set(6, 2, edge);

        for (int x = 3; x <= 8; x++)
            Set(x, 13, shackle);
        for (int y = 8; y <= 12; y++)
        {
            if (!open || y >= 11)
                Set(3, y, shackle);
            Set(8, y, shackle);
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    internal void Open(Action onComplete)
    {
        if (!TryOpen("Level 1 Challenge"))
            return;

        complete = onComplete;
        drawing = Resources.Load<Texture2D>(Art + "level1_drawing");
        answerIcons ??= DrawingAnswerIcons.Create();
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
        AssembleDrawing(panel);
        BuildHints(panel);

        Label(panel, "Instructions", "Select two answers", 48, 330, 245, 520, 64);
        for (int index = 0; index < Answers.Length; index++)
        {
            int answer = index;
            var button = MakeButton(panel, Answers[index], Answers[index], 48,
                330, 164 - 64 * index, 434, 56, () => ToggleAnswer(answer));
            answerFrames[index] = (Image)button.targetGraphic;
            var icon = Rect(Answers[index] + " Art", button.transform, -153, 0, 48, 48)
                .gameObject.AddComponent<RawImage>();
            icon.texture = answerIcons[index];
            icon.raycastTarget = false;
        }

        feedback = Label(panel, "Answer Feedback", "", 32, 330, -176, 524, 84);
        submit = MakeButton(panel, "Check Answer", "Check answer", 48, 330, -263, 374, 69, CheckAnswer);
        search = MakeButton(panel, "Search for hints", "Back to the trail", 32, 330, -335, 322, 52, Close);
        search.gameObject.SetActive(false);
        RefreshChoices();
    }

    private void BuildHints(RectTransform panel)
    {
        var hintPanel = Frame(panel, "Hint Panel", "slot_cream_normal", -320, -203, 600, 322).rectTransform;
        var title = Label(hintPanel, "Hint Title", "", 48, 0, 123, 540, 54);
        var rows = new Text[Hints.Length];
        for (int index = 0; index < Hints.Length; index++)
        {
            rows[index] = Label(hintPanel, "Hint " + (index + 1), "", 32,
                -150, 75 - 46 * index, 232, 44, TextAnchor.MiddleLeft);
        }

        var pictureCaption = Label(hintPanel, "Picture Hint Status", "", 32, 137, 66, 258, 47);
        var picture = ShowPictureHint(hintPanel, 137, -24, 160, 120);
        var balance = Label(hintPanel, "Gem Balance", "", 32, -145, -118, 270, 50);
        var buy = MakeButton(hintPanel, "Buy Hint", $"Buy hint: {HintPrice}", 32, 142, -118, 246, 54);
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
                rows[index].text = found[index] ? Hints[index] : "Not found yet";
                rows[index].color = found[index] ? Ink : Muted;
            }
            title.text = $"Hints ({count + (boughtHint ? 1 : 0)}/3)";
            pictureCaption.text = boughtHint ? "Picture hint" : "Picture hint locked";
            picture.gameObject.SetActive(boughtHint);
            balance.text = $"You have: {GameSession.Gems} gems";
            buy.gameObject.SetActive(!boughtHint);
            buy.interactable = !boughtHint && GameSession.Gems >= HintPrice;
        }

        void BuyHint()
        {
            if (!boughtHint && GameSession.TrySpendGems(HintPrice))
                boughtHint = true;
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
        search.gameObject.SetActive(false);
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
            bool missingFreeHint = Array.IndexOf(found, false) >= 0;
            feedback.text = "Not quite. Try again for free.";
            if (missingFreeHint && !boughtHint)
                feedback.text += "\nFind the missing hints or buy the picture hint.";
            else if (missingFreeHint)
                feedback.text += "\nFind the missing hints on the trail.";
            else if (!boughtHint)
                feedback.text += "\nYou can buy the picture hint.";
            search.gameObject.SetActive(missingFreeHint);
            choices.Clear();
            RefreshChoices();
            return;
        }

        NewPage("Correct Answer");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 960, 810).rectTransform;
        Label(panel, "Title", "You guessed right!", 80, 0, 334, 840, 102);
        ShowDrawing(panel, 0, 22, 780, 524, new Rect(0, 0, 1, 1));
        var next = MakeButton(panel, "Continue", "Continue", 48, 0, -326, 310, 74, () =>
            ShowSpeech(FirstSpeech, () => ShowSpeech(SecondSpeech, Finish)));
        EventSystem.current?.SetSelectedGameObject(next.gameObject);
    }

    private void AssembleDrawing(RectTransform parent)
    {
        var mat = DrawingBorder(parent, -320, 95, 528, 198);
        if (drawing == null)
            return;

        var pieces = new RectTransform[RequiredPieces];
        var positions = new Vector2[RequiredPieces];
        for (int index = 0; index < RequiredPieces; index++)
        {
            int column = index % 2;
            int row = index / 2;
            positions[index] = new Vector2((column - 0.5f) * 264, (row - 0.5f) * 99);
            var piece = Rect("Drawing Piece " + (index + 1), mat, 0, 0, 264, 99);
            var art = piece.gameObject.AddComponent<RawImage>();
            art.texture = drawing;
            art.uvRect = new Rect(column * 0.5f, 0.5f + row * 0.25f, 0.5f, 0.25f);
            art.raycastTarget = false;
            pieces[index] = piece;
        }
        StartCoroutine(JoinPieces());

        IEnumerator JoinPieces()
        {
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < 0.42f)
            {
                if (!mat || !mat.gameObject.activeInHierarchy)
                    yield break;
                float progress = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - start) / 0.42f);
                for (int index = 0; index < pieces.Length; index++)
                    pieces[index].anchoredPosition = positions[index] + positions[index].normalized * (10f * (1f - progress));
                yield return null;
            }
            if (mat && mat.gameObject.activeInHierarchy)
                for (int index = 0; index < pieces.Length; index++)
                    pieces[index].anchoredPosition = positions[index];
        }
    }

    private RectTransform ShowDrawing(RectTransform parent, float x, float y, float width, float height, Rect uv)
    {
        var mat = DrawingBorder(parent, x, y, width, height);
        if (drawing == null)
            return mat;

        float aspect = (float)drawing.width / drawing.height * uv.width / uv.height;
        float imageWidth = Mathf.Min(width, height * aspect);
        var art = Rect("Drawing", mat, 0, 0, imageWidth, imageWidth / aspect).gameObject.AddComponent<RawImage>();
        art.texture = drawing;
        art.uvRect = uv;
        art.raycastTarget = false;
        return mat;
    }

    /// The paid picture hint: the whole drawing, with the left half of the elephant (bottom left) covered.
    private RectTransform ShowPictureHint(RectTransform parent, float x, float y, float width, float height)
    {
        var mat = ShowDrawing(parent, x, y, width, height, new Rect(0, 0, 1, 1));
        var art = mat.Find("Drawing") as RectTransform;
        if (art == null)
            return mat;

        var cover = Rect("Cover", art, 0, 0, 0, 0);
        cover.anchorMin = Vector2.zero;
        cover.anchorMax = new Vector2(0.46f, 0.5f);
        cover.offsetMin = cover.offsetMax = Vector2.zero;
        var coverImage = cover.gameObject.AddComponent<Image>();
        coverImage.color = new Color32(177, 149, 114, 255);
        coverImage.raycastTarget = false;

        var mark = Rect("Hidden", cover, 0, 0, 0, 0);
        mark.anchorMin = mark.anchorMax = new Vector2(0.5f, 0.5f);
        float size = Mathf.Min(width * 0.46f, height * 0.5f) * 0.55f;
        mark.sizeDelta = new Vector2(size, size);
        var markImage = mark.gameObject.AddComponent<Image>();
        markImage.sprite = LoadSprite("icon_question");
        markImage.preserveAspect = true;
        markImage.raycastTarget = false;
        return mat;
    }

    private static RectTransform DrawingBorder(RectTransform parent, float x, float y, float width, float height)
    {
        var mat = Rect("Drawing Border", parent, x, y, width + 12, height + 12).gameObject.AddComponent<Image>();
        mat.color = new Color32(177, 149, 114, 255);
        mat.raycastTarget = false;
        return mat.rectTransform;
    }

    private void Finish()
    {
        var onComplete = complete;
        Close();
        onComplete?.Invoke();
    }

    protected override void OnDestroy()
    {
        if (answerIcons != null)
            foreach (var icon in answerIcons)
                Destroy(icon);
        foreach (var sprite in new[] { lockedSprite, unlockedSprite })
        {
            if (sprite == null)
                continue;
            Destroy(sprite.texture);
            Destroy(sprite);
        }
        if (promptCanvas != null)
            Destroy(promptCanvas.gameObject);
        base.OnDestroy();
    }
}
