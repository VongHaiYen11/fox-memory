using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class StoryChapterFinish : MonoBehaviour
{
    [SerializeField, Range(1, StoryProgress.ChapterCount)] private int chapter;
    [SerializeField] private StoryCompletionDialog completionDialog;

    private bool finished;
    private Level1Challenge drawing;
    private Level2Challenge rose;
    private Level3Challenge wheat;

    internal int Chapter => chapter;
    internal StoryDialogTheme DialogTheme => new StoryDialogTheme(chapter, completionDialog.PanelSprite, completionDialog.Ink);

    private void Start()
    {
        if (chapter == 1)
        {
            EagleGate.GetOrCreate(this);
            drawing = gameObject.AddComponent<Level1Challenge>();
            drawing.SetTheme(DialogTheme);
            drawing.PlaceHints();
        }
        else if (chapter == 2)
        {
            rose = gameObject.AddComponent<Level2Challenge>();
            rose.SetTheme(DialogTheme);
        }
        else if (chapter == 3)
        {
            wheat = gameObject.AddComponent<Level3Challenge>();
            wheat.SetTheme(DialogTheme);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponentInParent<FoxyController>();
        if (finished || player == null || player.IsDead || Time.timeScale <= 0f)
            return;

        if (drawing != null)
            drawing.Open(CompleteChapter);
        else if (rose != null)
            rose.Open(CompleteChapter);
        else if (wheat != null)
            wheat.Open(CompleteChapter);
        else
            CompleteChapter();
    }

    private void CompleteChapter()
    {
        if (finished)
            return;

        finished = true;
        // Two-player match: winning the challenge wins the round for Foxy; no progress or gems are saved.
        if (TwoPlayerMatch.Active != null)
        {
            TwoPlayerMatch.Active.FoxyWins();
            return;
        }
        // Finishing the chapter keeps the gems collected during this run.
        GameSession.BankLevelGems();
        StoryProgress.Complete(chapter);
        // Menu or next chapter, in the same window as the hint dialogs.
        var dialog = gameObject.AddComponent<ChapterCompleteDialog>();
        dialog.SetTheme(DialogTheme);
        dialog.Show(chapter);
    }
}
