using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// At the start of every story chapter, once the controls guide (if it opened) is closed, Helper tells Foxy what
/// this chapter is about (HelperScript.ChapterStart), plus the Shade warning in 2 Players.
/// Done turns true when Helper has finished, so the 2 Players match can start Shade's conversation after it.
public sealed class HelperIntro : MonoBehaviour
{
    public static bool Done { get; private set; }

    static bool bootstrapped;
    static readonly HashSet<(int Chapter, bool TwoPlayer)> shown = new();
    int chapter;
    bool twoPlayer;
    FoxyController player;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (bootstrapped) return;
        bootstrapped = true;
        SceneManager.sceneLoaded += (scene, mode) => CreateForScene();
        CreateForScene();
    }

    static void CreateForScene()
    {
        if (FindAnyObjectByType<HelperIntro>() != null) return;
        Done = true;
        if (SceneManager.GetActiveScene().name.StartsWith("SkillTest_"))
        {
            return;
        }
        var finish = FindAnyObjectByType<StoryChapterFinish>();
        var foxy = FindAnyObjectByType<FoxyController>();
        if (finish == null || foxy == null) return;

        var intro = new GameObject("Helper Intro").AddComponent<HelperIntro>();
        intro.chapter = finish.Chapter;
        intro.twoPlayer = TwoPlayerSettings.Enabled;
        intro.player = foxy;
        Done = shown.Contains((intro.chapter, intro.twoPlayer));
    }

    IEnumerator Start()
    {
        if (Done) yield break;
        // The controls guide opens one frame after the scene starts; let it go first.
        yield return null;
        yield return null;
        while (ControlsGuide.AnyOpen || HelperDialog.IsOpen || Time.timeScale <= 0f)
            yield return null;

        shown.Add((chapter, twoPlayer));
        HelperDialog.Show(Lines(), () => Done = true);
    }

    List<string> Lines()
    {
        var lines = new List<string>(HelperScript.ChapterStart(chapter));
        if (twoPlayer) lines.Add(HelperScript.ShadeWarning);
        return lines;
    }

    void Update()
    {
        if (Keyboard.current?.oKey.wasPressedThisFrame == true) Replay();
    }

    internal void Replay()
    {
        if (!Done || player == null || player.IsDead || ControlsGuide.AnyOpen ||
            HelperDialog.IsOpen || Time.timeScale <= 0f)
            return;
        HelperDialog.Show(Lines());
    }
}
