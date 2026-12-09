using UnityEngine;

public static class StoryProgress
{
    private const string SaveKey = "FoxMemory.Story.CompletedChapters";
    public const int ChapterCount = 3;

    private static int Completed => Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, 0), 0, ChapterCount);
    public static int LatestUnlocked => Mathf.Min(Completed + 1, ChapterCount);

    public static bool IsUnlocked(int chapter) => chapter >= 1 && chapter <= LatestUnlocked;

    public static void Complete(int chapter)
    {
        if (chapter != Completed + 1 || chapter > ChapterCount)
            return;

        PlayerPrefs.SetInt(SaveKey, chapter);
        PlayerPrefs.Save();
    }
}
