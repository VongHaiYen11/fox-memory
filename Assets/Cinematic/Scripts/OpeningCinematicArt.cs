using UnityEngine;

/// The existing project art the opening cinematic uses. Filled in by Tools > Fox Memory > Build Opening Cinematic
/// (OpeningCinematicBuilder); nothing here is new artwork.
[System.Serializable]
public class OpeningCinematicArt
{
    [Header("Night sky (night-background 1-3)")]
    public Sprite nightSky;
    public Sprite nightCloudsFar;
    public Sprite nightCloudsNear;

    [Header("Scene 2 landscapes")]
    public Sprite sunnyBack;
    public Sprite sunnyMiddle;
    public Sprite forestBack;
    [Tooltip("FieldPlatform/sunset-bg 1-6, back to front.")]
    public Sprite[] fieldSunset;

    [Header("Field tiles")]
    public Sprite groundTop;
    public Sprite groundFill;
    public Sprite wheatTall;
    public Sprite wheatShort;

    [Header("Foxy")]
    public Sprite[] foxIdle;
    public Sprite[] foxRun;
    public Sprite foxLookUp;

    [Header("Memory fragment and effects")]
    public Sprite fragment;
    public Sprite fragmentGlow;
    public Sprite[] sparkle;
    public Sprite[] pickupBurst;

    [Header("Memory cards")]
    public Texture2D drawing;
    public Sprite rose;
    public Sprite roseGlow;
    public Sprite woodFrame;
    public Sprite creamPaper;

    [Header("UI")]
    public Font font;
    public Sprite skipArrow;
    public Sprite skipArrowHover;
    public Sprite skipArrowPressed;
}
