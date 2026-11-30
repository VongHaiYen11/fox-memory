using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class StoryChapterFinish : MonoBehaviour
{
    [SerializeField, Range(1, StoryProgress.ChapterCount)] private int chapter;
    [SerializeField] private StoryCompletionDialog completionDialog;

    private bool finished;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (finished || other.GetComponentInParent<FoxyController>() == null)
            return;

        finished = true;
        StoryProgress.Complete(chapter);
        Instantiate(completionDialog).Show(chapter);
    }
}
