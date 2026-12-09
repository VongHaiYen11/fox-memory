using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class Level2Challenge : ChapterChallengeDialog
{
    private const string Reward = "It is the time you spent caring for it that makes it special";
    private const string Story = "It's the time you spent on your rose that makes your rose so important... People have forgotten this truth, but you mustn't forget it. You become responsible forever for what you've tamed. You're responsible for your rose.";
    private static readonly CollectibleKind[] Keepsakes =
    {
        CollectibleKind.Rose, CollectibleKind.WateringCan, CollectibleKind.Hourglass
    };
    private static readonly Color Missing = new Color32(143, 88, 77, 255);
    private static readonly Color Gathered = new Color32(70, 107, 60, 255);
    private FoxyController player;
    private bool rewardShown;
    private bool missionShown;

    private void Awake() => player = FindAnyObjectByType<FoxyController>();

    private void LateUpdate()
    {
        if (rewardShown || player == null || player.IsDead || !HaveKeepsakes() || !TryOpen("Level 2 Rose Reward"))
            return;

        ShowReward(Close);
    }

    /// Reaching the house: Helper says "not yet" without all the pieces. With them, Helper explains the real mission
    /// (the hidden keepsakes) the first time, reminds Foxy on later visits, or, with every keepsake found,
    /// leads into the rose's reward and story.
    internal void Open(Action onComplete)
    {
        if (HelperDialog.IsOpen)
            return;
        if (GameSession.PuzzlePieces < RequiredPieces)
        {
            HelperDialog.Show(string.Format(HelperScript.NotYet, GameSession.PuzzlePieces, RequiredPieces));
            return;
        }

        if (HaveKeepsakes())
        {
            missionShown = true;
            HelperDialog.Show(HelperScript.Chapter2AllKeepsakes, () =>
            {
                if (TryOpen("Level 2 Challenge"))
                    FinishStory(onComplete);
            });
            return;
        }

        var lines = missionShown ? new[] { HelperScript.Chapter2KeepsakesMissing } : HelperScript.Chapter2Mission;
        missionShown = true;
        HelperDialog.Show(lines, () => ShowRequirements(onComplete));
    }

    /// The Rose screen: puzzle pieces and keepsakes, found / missing.
    private void ShowRequirements(Action onComplete)
    {
        if (!TryOpen("Level 2 Challenge"))
            return;

        bool havePieces = GameSession.PuzzlePieces >= RequiredPieces;
        bool haveKeepsakes = HaveKeepsakes();
        bool ready = havePieces && haveKeepsakes;
        NewPage("Rose Requirements");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 1160, 690).rectTransform;
        Label(panel, "Title", "The Rose", 96, 0, 257, 960, 118);
        string status = !havePieces ? "Collect all 4 puzzle pieces to unlock the challenge."
            : !haveKeepsakes ? "Return to the trail and collect the missing keepsakes."
            : "You found all the pieces and keepsakes!";
        Label(panel, "Requirements Status", status, 48, 0, 150, 1012, 84);
        AddTile(panel, CollectibleKind.Puzzle, -378, $"{Mathf.Min(GameSession.PuzzlePieces, RequiredPieces)}/{RequiredPieces}", havePieces);
        for (int index = 0; index < Keepsakes.Length; index++)
        {
            var kind = Keepsakes[index];
            bool found = GameSession.HasCollected(kind);
            AddTile(panel, kind, -126 + index * 252, found ? "Found" : "Missing", found);
        }

        var button = MakeButton(panel, ready ? "Continue" : "Back to the trail", ready ? "Continue" : "Back to the trail",
            48, 0, -242, 362, 78, ready ? () => FinishStory(onComplete) : Close);
        if (ready) ButtonKey.Confirm(button);
        else ButtonKey.Back(button);
        EventSystem.current?.SetSelectedGameObject(button.gameObject);
    }

    private void FinishStory(Action onComplete)
    {
        if (!rewardShown)
            ShowReward(ShowStory);
        else
            ShowStory();

        void ShowStory() => ShowSpeech(Story, () =>
        {
            Close();
            onComplete?.Invoke();
        });
    }

    private void ShowReward(Action next)
    {
        rewardShown = true;
        ShowSpeech(Reward, next);
    }

    private static bool HaveKeepsakes()
    {
        foreach (var kind in Keepsakes)
            if (!GameSession.HasCollected(kind))
                return false;
        return true;
    }

    private void AddTile(RectTransform parent, CollectibleKind kind, float x, string status, bool found)
    {
        var tile = Frame(parent, kind + " Tile", "slot_cream_normal", x, -39, 222, 222).rectTransform;
        var icon = Rect("Icon", tile, 0, 32, 110, 110).gameObject.AddComponent<Image>();
        icon.sprite = LoadSprite(LevelCollectibles.SpriteName(kind));
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        Label(tile, "Name", LevelCollectibles.DisplayName(kind), 32, 0, -50, 206, 39);
        Label(tile, "Status", status, 32, 0, -81, 192, 36).color = found ? Gathered : Missing;
    }
}
