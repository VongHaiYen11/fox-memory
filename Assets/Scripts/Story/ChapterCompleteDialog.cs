using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Shown when a story chapter is finished, in the same window as the hint dialogs: what was finished and two
/// buttons, "Menu" (cream) back to the main menu and "Next chapter" (wood, selected) into the next chapter.
/// Both look pushed in when chosen (ButtonPressShift).
/// After the last chapter only "Menu" is shown.
public sealed class ChapterCompleteDialog : ChapterChallengeDialog
{
    private const string MenuScene = "Assets/Scenes/MainMenu.unity";
    private static readonly string[] ChapterNames = { "The Drawing", "The Rose", "The Golden Wheat" };
    private bool leaving;

    internal void Show(int chapter)
    {
        if (!TryOpen("Chapter Complete"))
            return;

        int nextChapter = chapter + 1;
        int nextScene = nextChapter <= StoryProgress.ChapterCount
            ? SceneUtility.GetBuildIndexByScenePath($"Assets/Scenes/Level{nextChapter}.unity")
            : -1;
        bool hasNext = nextScene >= 0 && StoryProgress.IsUnlocked(nextChapter);
        bool lastChapter = chapter >= StoryProgress.ChapterCount;

        NewPage("Chapter Complete");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 960, 560).rectTransform;
        Label(panel, "Title", lastChapter ? "Story complete!" : $"Chapter {chapter} complete!", 80, 0, 180, 840, 100);
        string body = lastChapter
            ? "You completed Story Mode!"
            : hasNext
                ? $"You finished {Name(chapter)}.\nReady for {Name(nextChapter)}?"
                : $"You finished {Name(chapter)}.";
        Label(panel, "Message", body, 48, 0, 30, 840, 130);

        int menuIndex = SceneUtility.GetBuildIndexByScenePath(MenuScene);
        var menu = PressButton(panel, "Menu", "Menu", hasNext ? -210 : 0, 300, "cream", () => Go(menuIndex));
        if (hasNext)
        {
            var next = PressButton(panel, "Next Chapter", "Next chapter", 170, 380, "wood", () => Go(nextScene));
            ButtonKey.Back(menu);
            ButtonKey.Confirm(next);
            EventSystem.current?.SetSelectedGameObject(next.gameObject);
        }
        else
        {
            ButtonKey.Confirm(menu);   // the only way on
            EventSystem.current?.SetSelectedGameObject(menu.gameObject);
        }
    }

    /// A kit button in exactly this colour (not the chapter's), shown pressed for a moment before it acts.
    private Button PressButton(RectTransform panel, string name, string title, float x, float width, string color,
        System.Action act)
    {
        ButtonPressShift press = null;
        var button = MakeButton(panel, name, title, 48, x, -170, width, 84, () =>
        {
            if (!leaving) press.PressThen(act);
        }, color, exactColor: true);
        press = button.gameObject.AddComponent<ButtonPressShift>();
        return button;
    }

    private static string Name(int chapter) =>
        chapter >= 1 && chapter <= ChapterNames.Length ? ChapterNames[chapter - 1] : $"Chapter {chapter}";

    private void Go(int buildIndex)
    {
        if (leaving || buildIndex < 0)
            return;
        leaving = true;
        Close();
        SceneManager.LoadScene(buildIndex);
    }
}
