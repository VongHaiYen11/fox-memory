using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class StoryCompletionDialog : MonoBehaviour
{
    [SerializeField] private Text message;
    [SerializeField] private Button backButton;
    [SerializeField] private Button nextButton;

    private float previousTimeScale;
    private bool paused;
    private bool leaving;

    internal Sprite PanelSprite => message.transform.parent.GetComponent<Image>().sprite;
    internal Color Ink => message.color;

    public void Show(int chapter)
    {
        int nextChapter = chapter + 1;
        int nextScene = nextChapter <= StoryProgress.ChapterCount
            ? SceneUtility.GetBuildIndexByScenePath($"Assets/Scenes/Level{nextChapter}.unity")
            : -1;
        bool hasNext = nextScene >= 0 && StoryProgress.IsUnlocked(nextChapter);
        message.text = chapter == StoryProgress.ChapterCount
            ? "You completed Story Mode!"
            : $"You finished Level {chapter}!";
        nextButton.gameObject.SetActive(hasNext);
        if (hasNext)
            nextButton.onClick.AddListener(() => Navigate(nextScene));
        else
            CenterBackButton();

        backButton.onClick.AddListener(() =>
            Navigate(SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainMenu.unity")));

        if (EventSystem.current == null)
        {
            var eventSystem = new GameObject("Completion Event System");
            eventSystem.transform.SetParent(transform, false);
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();
        }

        previousTimeScale = Time.timeScale;
        paused = true;
        Time.timeScale = 0;
        EventSystem.current?.SetSelectedGameObject((hasNext ? nextButton : backButton).gameObject);
    }

    private void Navigate(int scene)
    {
        if (leaving || scene < 0)
            return;

        leaving = true;
        ResumeTime();
        SceneManager.LoadScene(scene);
    }

    private void CenterBackButton()
    {
        var rect = (RectTransform)backButton.transform;
        float halfWidth = (rect.anchorMax.x - rect.anchorMin.x) * 0.5f;
        rect.anchorMin = new Vector2(0.5f - halfWidth, rect.anchorMin.y);
        rect.anchorMax = new Vector2(0.5f + halfWidth, rect.anchorMax.y);
    }

    private void OnDestroy() => ResumeTime();

    private void ResumeTime()
    {
        if (!paused)
            return;

        Time.timeScale = previousTimeScale;
        paused = false;
    }
}
