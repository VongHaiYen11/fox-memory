using UnityEngine;

/// Two-player Story Mode options picked on the main menu (saved between sessions).
public static class TwoPlayerSettings
{
    const string EnabledKey = "FoxMemory.TwoPlayer.Enabled";
    const string SecondsKey = "FoxMemory.TwoPlayer.TurnSeconds";
    public const int MinSeconds = 5, MaxSeconds = 60, DefaultSeconds = 15;

    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(EnabledKey, 0) == 1;
        set { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// How long each turn lasts: the villain builds for this long, then Foxy runs for this long.
    public static int TurnSeconds
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(SecondsKey, DefaultSeconds), MinSeconds, MaxSeconds);
        set { PlayerPrefs.SetInt(SecondsKey, Mathf.Clamp(value, MinSeconds, MaxSeconds)); PlayerPrefs.Save(); }
    }
}
