using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class Level1Challenge : ChapterChallengeDialog
{
    private const int HintPrice = 5;
    private const string FirstSpeech = "My drawing was not a picture of a hat. It was a picture of a boa constrictor digesting an elephant";
    private const string SecondSpeech = "Grown-ups never understand anything by themselves, and it is tiresome for children to be always and forever explaining things to them";
    private static readonly string[] SignNames = { "sign", "sign - danger ahead" };
    private static readonly string[] Hints = { "Animal", "Imagination" };
    private static readonly string[] Answers = { "Boa", "Elephant", "Hat", "Box", "Sheep" };
    private static readonly Color Muted = new Color32(119, 88, 73, 255);
    private static readonly Color Selected = new Color32(179, 224, 159, 255);

    private readonly bool[] found = new bool[Hints.Length];
    private readonly GameObject[] markers = new GameObject[Hints.Length];
    private readonly HashSet<int> choices = new HashSet<int>();
    private readonly Image[] answerFrames = new Image[Answers.Length];
    private Texture2D[] answerIcons;
    private bool boughtHint;
    private Texture2D drawing;
    private Button submit;
    private Text feedback;
    private Button search;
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
        var picture = ShowDrawing(hintPanel, 137, -27, 245, 92, new Rect(0, 0, 1, 0.5f));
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
        base.OnDestroy();
    }
}
