using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// At the start of every story chapter, once the controls guide (if it opened) is closed, Helper tells Foxy what
/// this chapter is about (HelperScript.ChapterStart), plus the Shade warning in 2 Players.
/// Done turns true when Helper has finished, so the 2 Players match can start Shade's conversation after it.
public sealed class HelperIntro : MonoBehaviour
{
    public static bool Done { get; private set; }

    static bool bootstrapped;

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
        Done = false;
        if (FindAnyObjectByType<HelperIntro>() != null) return;
        if (SceneManager.GetActiveScene().name.StartsWith("SkillTest_"))
        {
            Done = true;   // skill test scenes (copies of Level 1) skip the story
            return;
        }
        if (FindAnyObjectByType<StoryChapterFinish>() == null || FindAnyObjectByType<FoxyController>() == null)
        {
            Done = true;   // not a story chapter: nothing to wait for
            return;
        }
        new GameObject("Helper Intro").AddComponent<HelperIntro>();
    }

    IEnumerator Start()
    {
        // The controls guide opens one frame after the scene starts; let it go first.
        yield return null;
        yield return null;
        while (ControlsGuide.AnyOpen || HelperDialog.IsOpen || Time.timeScale <= 0f)
            yield return null;

        var finish = FindAnyObjectByType<StoryChapterFinish>();
        var lines = new List<string>(HelperScript.ChapterStart(finish != null ? finish.Chapter : 1));
        if (TwoPlayerSettings.Enabled) lines.Add(HelperScript.ShadeWarning);
        HelperDialog.Show(lines, () => Done = true);
    }
}
