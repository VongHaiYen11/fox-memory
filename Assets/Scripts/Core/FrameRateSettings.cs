using UnityEngine;

/// Caps the frame rate so it stays steady instead of running as fast as possible.
/// Runs automatically when the game starts (no GameObject needed). Change TargetFps to taste.
public static class FrameRateSettings
{
    public const int TargetFps = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
        QualitySettings.vSyncCount = 0;          // VSync would override targetFrameRate
        Application.targetFrameRate = TargetFps;
    }
}
