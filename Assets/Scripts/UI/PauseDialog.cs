using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// The in-game Pause window (opened by the pause button or Esc), in the same window as the hint dialogs:
///   Pause
///   [Continue]      wood, selected
///   [Restart]       cream
///   [Quit to menu]  red, white text
/// Restart and Quit first ask "Are you sure?" with what will be lost, and two buttons: "Not sure" (cream,
/// selected: back to the Pause window) and "Sure" (red, white text). P goes back one step.
public sealed class PauseDialog : ChapterChallengeDialog
{
    private Action restart, quit;
    private bool story;
    private bool open, confirming;
    private float shownAt;

    public bool IsOpen => open;

    internal void Show(bool storyChapter, Action onRestart, Action onQuit)
    {
        if (open || !TryOpen("Pause"))
            return;
        open = true;
        story = storyChapter;
        restart = onRestart;
        quit = onQuit;
        ShowMenu();
    }

    private void ShowMenu()
    {
        confirming = false;
        shownAt = Time.unscaledTime;
        NewPage("Pause");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 720, 600).rectTransform;
        Label(panel, "Title", "Pause", 96, 0, 196, 600, 110);
        var resume = PressButton(panel, "Continue", "Continue", 0, 56, 400, "wood", Resume);
        // Space continues: its slate key sitting on the button's top-right corner, like the hotbar's 1-4 badges.
        KeyPrompt.AddBadge((RectTransform)resume.transform, "space");
        var restartButton = PressButton(panel, "Restart", "Restart", 0, -54, 400, "cream", () => Confirm(RestartWarning(), restart));
        var quitButton = PressButton(panel, "Quit", "Quit to menu", 0, -164, 400, "red", () => Confirm(QuitWarning(), quit));
        ButtonKey.Add(restartButton, "r", false, Key.R);
        ButtonKey.Add(quitButton, "q", false, Key.Q);
        quitButton.transform.Find("Label").GetComponent<Text>().color = Color.white;   // white on red
        EventSystem.current?.SetSelectedGameObject(resume.gameObject);
    }

    private string QuitWarning() => story
        ? "If you quit now, the gems and puzzle pieces you collected in this chapter will be lost, and next time you will start it from the beginning."
        : "If you quit now, this run ends here. The gems you picked up in it are kept.";

    private string RestartWarning() => story
        ? "If you restart, the gems and puzzle pieces you collected in this chapter will be lost and you will start it from the beginning."
        : "If you restart, this run ends here and a new one begins. The gems you picked up in it are kept.";

    private void Confirm(string warning, Action yes)
    {
        confirming = true;
        shownAt = Time.unscaledTime;
        NewPage("Are You Sure");
        var panel = Frame(page, "Window", "window_cream", 0, 0, 1000, 600).rectTransform;
        Label(panel, "Title", "Are you sure?", 80, 0, 196, 880, 100);
        Label(panel, "Warning", warning, 48, 0, 30, 880, 220);
        var stay = PressButton(panel, "Not Sure", "Not sure", -200, -196, 340, "cream", ShowMenu);
        var sure = PressButton(panel, "Sure", "Sure", 200, -196, 340, "red", () =>
        {
            open = false;
            Close();          // game time back on before the scene changes
            yes?.Invoke();
        });
        sure.transform.Find("Label").GetComponent<Text>().color = Color.white;   // white on red, like Quit to menu
        KeyPrompt.AddBadge((RectTransform)stay.transform, "x");   // X / P go back (LevelPauseMenu)
        ButtonKey.Confirm(sure);
        EventSystem.current?.SetSelectedGameObject(stay.gameObject);
    }

    /// Space: Continue, from the Pause window only.
    internal void Continue()
    {
        if (open && !confirming && Time.unscaledTime - shownAt >= 0.15f) Resume();
    }

    private void Resume()
    {
        if (!open) return;
        open = false;
        Close();
    }

    /// P: from "Are you sure?" back to the Pause window, from the Pause window back to the game.
    internal void Back()
    {
        if (!open || Time.unscaledTime - shownAt < 0.15f) return;
        if (confirming) ShowMenu();
        else Resume();
    }

    /// A kit button in exactly this colour, shown pressed for a moment before it acts.
    private Button PressButton(RectTransform panel, string name, string title, float x, float y, float width,
        string color, Action act)
    {
        ButtonPressShift press = null;
        var button = MakeButton(panel, name, title, 48, x, y, width, 84, () => press.PressThen(act), color,
            exactColor: true);
        press = button.gameObject.AddComponent<ButtonPressShift>();
        return button;
    }
}
