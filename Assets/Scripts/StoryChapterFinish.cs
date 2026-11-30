using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class StoryChapterFinish : MonoBehaviour
{
    [SerializeField, Range(1, StoryProgress.ChapterCount)] private int chapter;
    [SerializeField] private StoryCompletionDialog completionDialog;

    private bool finished;
    private Level1Challenge challenge;

    private void Start()
    {
        if (chapter != 1)
            return;

        challenge = gameObject.AddComponent<Level1Challenge>();
        challenge.PlaceHints();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponentInParent<FoxyController>();
        if (finished || player == null || player.IsDead || Time.timeScale <= 0f)
            return;

        if (challenge != null)
            challenge.Open(CompleteChapter);
        else
            CompleteChapter();
    }

    private void CompleteChapter()
    {
        if (finished)
            return;

        finished = true;
        // Finishing the chapter keeps the gems collected during this run.
        GameSession.BankLevelGems();
        StoryProgress.Complete(chapter);
        Instantiate(completionDialog).Show(chapter);
    }
}
