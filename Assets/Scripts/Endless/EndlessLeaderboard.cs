using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

internal static class EndlessLeaderboard
{
    internal const int Capacity = 5;
    private const string LegacyBestKey = "FoxMemory.Endless.BestDistance";
    private static string FilePath => Path.Combine(Application.persistentDataPath, "endless-leaderboard.txt");
    private static int LegacyBest => Mathf.FloorToInt(PlayerPrefs.GetFloat(LegacyBestKey, 0f));

    internal static IReadOnlyList<int> Read() => Read(FilePath, LegacyBest);

    internal static IReadOnlyList<int> Record(int distance, out bool newBest) =>
        Record(FilePath, distance, LegacyBest, out newBest);

    internal static List<int> Read(string path, int legacyBest)
    {
        var scores = new List<int>(Capacity);
        try
        {
            if (!File.Exists(path))
            {
                if (legacyBest > 0)
                    scores.Add(legacyBest);
                return scores;
            }

            foreach (string line in File.ReadLines(path))
                if (int.TryParse(line, NumberStyles.Integer, CultureInfo.InvariantCulture, out int score) && score >= 0)
                    Insert(scores, score);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            Debug.LogWarning($"[EndlessLeaderboard] Could not read scores: {exception.Message}");
        }
        return scores;
    }

    internal static IReadOnlyList<int> Record(string path, int distance, int legacyBest, out bool newBest)
    {
        var scores = Read(path, legacyBest);
        distance = Math.Max(0, distance);
        newBest = scores.Count == 0 || distance > scores[0];
        Insert(scores, distance);

        try
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            string temporary = path + ".tmp";
            File.WriteAllLines(temporary, scores.ConvertAll(value => value.ToString(CultureInfo.InvariantCulture)));
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            Debug.LogWarning($"[EndlessLeaderboard] Could not save scores: {exception.Message}");
        }
        return scores;
    }

    private static void Insert(List<int> scores, int distance)
    {
        int index = 0;
        while (index < scores.Count && scores[index] >= distance)
            index++;
        if (index == Capacity)
            return;

        scores.Insert(index, distance);
        if (scores.Count > Capacity)
            scores.RemoveAt(Capacity);
    }
}
