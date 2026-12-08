using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static CinematicUI;

/// The opening cinematic (scene OpeningCinematic, build index 0): five short scenes over the start of
/// "somewhere only we know", then the title card, then the main menu.
///   1  A Forgotten World    0 - 8 s   stars light up over the night sky, the clouds drift
///   2  The Lost Memories    8 - 18 s  Sunny Land, Forest and Field fade away, leaving glowing fragments
///   3  The Little Fox      18 - 28 s  a night field; Foxy walks up to the one fragment left
///   4  A Journey Begins    28 - 38 s  Foxy touches it: three vague memories flash side by side for ~2 s
///                                     (a sketch on torn paper, a flower silhouette, golden wheat glints) and
///                                     dissolve into light; nothing that gives away a chapter's clues
///   5  The Beginning       38 - 47 s  Foxy faces the horizon, the camera pulls back, title
/// Any key / button (or the arrow at the bottom right) skips to the title card; on the title card any key
/// opens the main menu. It plays by itself only on the first launch (saved once the title card shows); after
/// that, launching goes straight to the menu, and the play button in Game Modes replays it (PlayFromMenu).
/// Everything is built at runtime on one canvas from the existing art (OpeningCinematicArt).
/// Times are seconds from the start of the scene, which is also the start of the song.
public class OpeningCinematic : MonoBehaviour
{
    public OpeningCinematicArt art = new OpeningCinematicArt();
    [SerializeField] string menuScene = "Assets/Scenes/MainMenu.unity";

    public const string ScenePath = "Assets/Cinematic/OpeningCinematic.unity";
    /// PlayerPrefs: 1 once the player has seen the cinematic through to its title card (or skipped to it).
    public const string SeenKey = "FoxMemory.OpeningSeen";
    static bool replayRequested;

    /// Replays the cinematic from the menu (the play button in Game Modes).
    public static void PlayFromMenu()
    {
        int index = SceneUtility.GetBuildIndexByScenePath(ScenePath);
        if (index < 0) return;
        replayRequested = true;
        SceneManager.LoadScene(index);
    }

    const float TitleTime = 46.5f;
    const float GroundY = -300f;                     // top of the night field, in stage units
    static readonly Vector2 HeroSpot = new Vector2(220f, -150f);
    const float FoxStartX = -1000f, FoxEndX = 40f;

    static readonly Color Cream = new Color32(255, 241, 214, 255);
    static readonly Color Gold = new Color32(255, 214, 120, 255);
    static readonly Color SkyDark = new Color32(40, 40, 60, 255);
    static readonly Color DawnTint = new Color32(255, 226, 214, 255);
    static readonly Color NightGround = new Color32(96, 102, 160, 255);
    static readonly Color NightWheat = new Color32(70, 74, 128, 255);
    static readonly Color Faded = new Color32(110, 118, 170, 255);
    static readonly Color WarmLight = new Color32(255, 186, 120, 255);
    static readonly Color FragmentLight = new Color32(255, 226, 140, 255);
    static readonly Color CloudsNight = new Color32(140, 140, 180, 255);
    static readonly Color CloudsDawn = new Color32(170, 150, 165, 255);
    const float CloudsLowered = -240f;
    const int FragmentsPerLandscape = 2;
    const float FaintGlow = 0.18f, HeroGlow = 0.35f;
    const float HorizonAlpha = 0.4f;
    static readonly Vector2 EndFocus = new Vector2(0f, 20f);
    const float MemoryY = 130f;                       // the three flashback memories, above Foxy's head
    const float MemoryAlpha = 0.72f;                  // slightly see-through, like remembering
    static readonly Color PaperLight = new Color32(255, 236, 200, 255);
    static readonly Color FlowerLight = new Color32(255, 200, 214, 255);
    const float EndZoom = 0.92f;

    enum FoxPose { Hidden, Idle, Run, LookUp }

    class Fragment
    {
        public RectTransform rt;
        public Image halo;
        public Vector2 home, velocity;
        public float phase, born, fadeFrom = -1f;
        public float glow = FaintGlow;                 // halo strength; the one Foxy finds brightens
        public bool held;                             // moved by a tween: no drift
    }

    class Mote
    {
        public Image image;
        public Vector2 position, velocity;
        public float born, life, phase;
        public Color color;
    }

    class Memory
    {
        public CanvasGroup group;
        public Vector2 home, size;
        public Color light;
        public float phase;
    }

    class Star
    {
        public Image image;
        public float appearAt, phase;
    }

    class Landscape
    {
        public CanvasGroup group;
        public readonly List<Image> images = new List<Image>();
    }

    // Built objects
    RectTransform stage, fragmentLayer, moteLayer, bottomBar, topBar;
    Image sky, cloudsFar, cloudsNear, horizonGlow, fox, foxGlow, flash, fade, skipChevron;
    CanvasGroup nearClouds, ground, titleGroup, skipGroup;
    Landscape sunny, forest, field;
    Memory[] memories;
    readonly List<(Image image, float phase)> glints = new List<(Image, float)>();
    Text subtitle, title, tagline, prompt;
    readonly List<Fragment> fragments = new List<Fragment>();
    readonly List<Mote> motes = new List<Mote>();
    readonly List<Star> stars = new List<Star>();
    readonly List<(RectTransform rt, Vector2 home, float phase)> swaying = new List<(RectTransform, Vector2, float)>();
    Fragment hero;
    readonly System.Random random = new System.Random(7);

    // State
    float startTime, titleShownAt;
    Vector2 camFocus;
    float camZoom = 1f;
    float cloudsFarY;                                 // the far cloud bank sinks for the night field
    FoxPose pose = FoxPose.Hidden;
    float foxX = FoxStartX;
    bool skipped, titleShown, promptShown, leaving;

    float Clock => Time.time - startTime;

    bool passThrough;

    void Awake()
    {
        // Launched again after the first time: straight to the menu, nothing is built.
        passThrough = !replayRequested && PlayerPrefs.GetInt(SeenKey, 0) == 1;
        replayRequested = false;
        if (passThrough) GoToMenu();
    }

    void Start()
    {
        if (passThrough) return;
        startTime = Time.time;
        Build();
        StartCoroutine(Timeline());
    }

    // =================================================================== timeline

    IEnumerator Timeline()
    {
        // ---- 1  A Forgotten World
        Run(Tween(2.5f, t => fade.color = WithAlpha(Color.black, 1f - t)));
        Run(Tween(6f, t => sky.color = Color.Lerp(SkyDark, Color.white, t)));

        // ---- 2  The Lost Memories: each landscape shows for a moment, then fades and leaves fragments behind
        Run(ShowLandscape(sunny, 8.0f, 10.6f));
        Run(ShowLandscape(forest, 10.8f, 13.4f));
        Run(ShowLandscape(field, 13.6f, 16.4f));

        // ---- 3  The Little Fox
        yield return Until(17f);
        Run(Tween(2f, t => nearClouds.alpha = 1f - t));
        Run(Tween(2f, t => ground.alpha = t));
        Run(Tween(2.5f, t =>
        {
            cloudsFarY = CloudsLowered * t;
            cloudsFar.color = Color.Lerp(Color.white, CloudsNight, t);
        }));

        yield return Until(18f);
        hero = Nearest(HeroSpot);
        foreach (var f in fragments)
            if (f != hero) { f.fadeFrom = Time.time; f.velocity = new Vector2(f.velocity.x, 45f); }
        if (hero != null)
        {
            var found = hero;
            Run(MoveFragment(found, HeroSpot, 2.5f, 2f));
            Run(Tween(2.5f, t => found.glow = Mathf.Lerp(FaintGlow, HeroGlow, t)));
        }
        Run(CameraTo(new Vector2(-80f, -60f), 1.12f, 10f));

        yield return Until(19.5f);
        pose = FoxPose.Run;
        Run(Tween(5.6f, t => foxX = Mathf.Lerp(FoxStartX, FoxEndX, 1f - (1f - t) * (1f - t)), ease: false));

        yield return Until(25.2f);
        pose = FoxPose.Idle;

        // ---- 4  A Journey Begins: Foxy looks up, the fragment comes down to meet it
        yield return Until(28f);
        pose = FoxPose.LookUp;
        if (hero != null)
            Run(MoveFragment(hero, new Vector2(FoxEndX + 40f, GroundY + 150f), 1.1f, 2f));

        yield return Until(29.2f);
        TouchFragment();

        // Three fleeting memories at once, small and see-through, for about two seconds...
        yield return Until(29.6f);
        foreach (var memory in memories)
        {
            var m = memory;
            var rt = (RectTransform)m.group.transform;
            Run(Tween(0.6f, t =>
            {
                m.group.alpha = MemoryAlpha * t;
                rt.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, t);
            }));
        }

        // ...then they break up into light, and the focus comes back to Foxy.
        yield return Until(31.7f);
        foreach (var memory in memories)
            Dissolve(memory);
        yield return Until(32.2f);
        pose = FoxPose.Idle;
        Run(CameraTo(new Vector2(FoxEndX, -140f), 1.2f, 5.5f));

        // ---- 5  The Beginning: Foxy faces the horizon, the sky warms, the camera pulls back
        yield return Until(38f);
        pose = FoxPose.Idle;
        Run(CameraTo(EndFocus, EndZoom, 9f));
        Run(Tween(8f, t =>
        {
            horizonGlow.color = WithAlpha(WarmLight, HorizonAlpha * t);
            sky.color = Color.Lerp(Color.white, DawnTint, t);
            cloudsFar.color = Color.Lerp(CloudsNight, CloudsDawn, t);
        }));
        Run(RisingLights(38.5f, TitleTime + 2f));

        yield return Until(TitleTime);
        ShowTitle(1f);
    }

    IEnumerator ShowLandscape(Landscape scene, float inAt, float outAt)
    {
        yield return Until(inAt);
        var rt = (RectTransform)scene.group.transform;
        Run(Tween(outAt - inAt + 1.6f, t => rt.localScale = Vector3.one * (1f + 0.05f * t), ease: false));
        yield return Tween(1f, t => scene.group.alpha = t);

        yield return Until(outAt);
        for (int i = 0; i < FragmentsPerLandscape; i++)
            SpawnFragment(new Vector2(Range(-760f, 760f), Range(-220f, 300f)));
        yield return Tween(1.6f, t =>
        {
            foreach (var image in scene.images)
                image.color = Color.Lerp(Color.white, Faded, Mathf.Clamp01(t * 1.6f));
            scene.group.alpha = 1f - t;
        });
    }

    /// A memory breaks into small lights in its own colour that drift up and fade, and is gone.
    void Dissolve(Memory memory)
    {
        var group = memory.group;
        float from = group.alpha;
        Run(Tween(0.25f, t => group.alpha = from * (1f - t), ease: false));
        for (int i = 0; i < 14; i++)
        {
            var at = memory.home + new Vector2(Range(-0.5f, 0.5f) * memory.size.x, Range(-0.5f, 0.5f) * memory.size.y);
            var away = (at - memory.home).normalized * Range(20f, 60f) + new Vector2(0f, Range(30f, 80f));
            SpawnMote(at, away, Range(1.1f, 1.8f), memory.light);
        }
    }

    void TouchFragment()
    {
        Vector2 at = hero != null ? hero.home : new Vector2(FoxEndX + 40f, GroundY + 150f);
        if (hero != null)
        {
            fragments.Remove(hero);
            Destroy(hero.rt.gameObject);
            hero = null;
        }
        Run(PlayFrames(art.pickupBurst, at, 12f));
        for (int i = 0; i < 10; i++)
        {
            float angle = i * Mathf.PI * 2f / 10f;
            SpawnMote(at, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Range(90f, 160f), 1.4f);
        }
        Run(Tween(0.2f, t => flash.color = WithAlpha(Color.white, 0.45f * t), ease: false));
        Run(Delay(0.2f, Tween(0.6f, t => flash.color = WithAlpha(Color.white, 0.45f * (1f - t)))));
        Run(Tween(1.5f, t => foxGlow.color = WithAlpha(FragmentLight, 0.35f * t)));
    }

    IEnumerator RisingLights(float from, float to)
    {
        yield return Until(from);
        while (Clock < to)
        {
            SpawnMote(new Vector2(Range(-900f, 900f), GroundY + Range(0f, 40f)), new Vector2(Range(-6f, 6f), Range(35f, 60f)), 5f);
            yield return new WaitForSeconds(0.45f);
        }
    }

    // =================================================================== skip / title / leave

    void Update()
    {
        if (stage == null) return;

        if (!leaving && CinematicInput.AnyPressedThisFrame())
        {
            if (!titleShown) Skip();
            else if (promptShown) Leave();
        }

        float drift = skipped ? 1f : Mathf.Clamp01(Clock / 18f);
        sky.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(40f, -40f, drift), 0f);
        cloudsFar.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(80f, -80f, drift), cloudsFarY);
        cloudsNear.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(150f, -150f, drift), 0f);

        stage.localScale = Vector3.one * camZoom;
        stage.anchoredPosition = -camFocus * camZoom;

        UpdateStars();
        UpdateFragments();
        UpdateMotes();
        UpdateFox();
        UpdateSubtitle();
        foreach (var m in memories)
            m.group.transform.localPosition = m.home + new Vector2(0f, Mathf.Round(Mathf.Sin(Time.time * 1.4f + m.phase) * 2f) * 2f);
        foreach (var (image, phase) in glints)
            image.color = WithAlpha(Gold, 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3f + phase)));
        // The skip chevron steps one art pixel to the right and back: "next".
        skipChevron.rectTransform.anchoredPosition = new Vector2(Time.time % 1.2f < 0.6f ? 0f : Px, 0f);
        foreach (var (rt, home, phase) in swaying)
            rt.anchoredPosition = home + new Vector2(Mathf.Round(Mathf.Sin(Time.time * 1.6f + phase) * 1.5f) * 2f, 0f);

        if (promptShown)
            prompt.color = WithAlpha(Cream, 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin((Time.time - titleShownAt) * 3f)));
    }

    /// Jumps straight to the last shot with the title card.
    public void Skip()
    {
        if (titleShown || leaving) return;
        skipped = true;
        StopAllCoroutines();

        foreach (var f in fragments) Destroy(f.rt.gameObject);
        fragments.Clear();
        hero = null;
        foreach (var m in motes) Destroy(m.image.gameObject);
        motes.Clear();

        sky.color = DawnTint;
        cloudsFar.color = CloudsDawn;
        cloudsFarY = CloudsLowered;
        nearClouds.alpha = 0f;
        foreach (var scene in new[] { sunny, forest, field }) scene.group.alpha = 0f;
        ground.alpha = 1f;
        foreach (var m in memories) m.group.alpha = 0f;
        flash.color = Color.clear;
        horizonGlow.color = WithAlpha(WarmLight, HorizonAlpha);
        foxGlow.color = WithAlpha(FragmentLight, 0.35f);
        pose = FoxPose.Idle;
        foxX = FoxEndX;
        camFocus = EndFocus;
        camZoom = EndZoom;

        // A short dip to black hides the cut.
        fade.color = WithAlpha(Color.black, 0.85f);
        Run(Tween(0.6f, t => fade.color = WithAlpha(Color.black, 0.85f * (1f - t))));
        Run(RisingLights(0f, float.MaxValue));
        ShowTitle(0.5f);
    }

    void ShowTitle(float pace)
    {
        if (titleShown) return;
        titleShown = true;
        titleShownAt = Time.time;
        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();
        subtitle.text = "";
        Run(Tween(0.4f, t => skipGroup.alpha = 1f - t));
        skipGroup.blocksRaycasts = false;

        titleGroup.alpha = 1f;
        Run(Tween(1.5f * pace, t => title.color = WithAlpha(Gold, t)));
        Run(Delay(1.2f * pace, Tween(1.2f * pace, t => tagline.color = WithAlpha(Cream, t))));
        Run(Delay(2.6f * pace, Tween(0.01f, _ => promptShown = true)));
    }

    void Leave()
    {
        if (leaving) return;
        leaving = true;
        GameAudio.FadeOutMusic();
        StartCoroutine(Tween(1f, t => fade.color = WithAlpha(Color.black, t)));
        StartCoroutine(Delay(1.05f, Then(GoToMenu)));
    }

    void GoToMenu()
    {
        int index = SceneUtility.GetBuildIndexByScenePath(menuScene);
        if (index >= 0) SceneManager.LoadScene(index);
        else SceneManager.LoadScene("MainMenu");
    }

    static IEnumerator Then(Action action)
    {
        action();
        yield break;
    }

    // =================================================================== per-frame animation

    void UpdateStars()
    {
        float clock = skipped ? 99f : Clock;
        foreach (var star in stars)
        {
            float shown = Mathf.Clamp01((clock - star.appearAt) / 1.2f);
            float twinkle = 0.55f + 0.45f * Mathf.Sin(Time.time * 2.2f + star.phase);
            star.image.color = WithAlpha(Color.white, shown * twinkle);
            if (art.sparkle != null && art.sparkle.Length > 0)
                star.image.sprite = art.sparkle[(int)(Time.time * 5f + star.phase * 3f) % art.sparkle.Length];
        }
    }

    void UpdateFragments()
    {
        for (int i = fragments.Count - 1; i >= 0; i--)
        {
            var f = fragments[i];
            float age = Time.time - f.born;
            if (!f.held) f.home += f.velocity * Time.deltaTime;
            f.rt.anchoredPosition = f.home + new Vector2(0f, Mathf.Sin(age * 1.6f + f.phase) * 8f);
            f.halo.color = WithAlpha(FragmentLight, f.glow * (1f + 0.4f * Mathf.Sin(age * 2.4f + f.phase)));

            float grow = Mathf.Clamp01(age / 0.6f);
            float alpha = grow;
            if (f.fadeFrom >= 0f)
                alpha *= 1f - Mathf.Clamp01((Time.time - f.fadeFrom) / 2f);
            f.rt.GetComponent<CanvasGroup>().alpha = alpha;
            if (!f.held) f.rt.localScale = Vector3.one * Smooth(grow);
            if (f.fadeFrom >= 0f && alpha <= 0f)
            {
                Destroy(f.rt.gameObject);
                fragments.RemoveAt(i);
            }
        }
    }

    void UpdateMotes()
    {
        for (int i = motes.Count - 1; i >= 0; i--)
        {
            var m = motes[i];
            float age = Time.time - m.born;
            if (age >= m.life)
            {
                Destroy(m.image.gameObject);
                motes.RemoveAt(i);
                continue;
            }
            m.position += m.velocity * Time.deltaTime;
            m.image.rectTransform.anchoredPosition = m.position + new Vector2(Mathf.Sin(age * 2f + m.phase) * 10f, 0f);
            float t = age / m.life;
            m.image.color = WithAlpha(m.color, Mathf.Min(1f, t * 5f) * (1f - t));
            if (art.sparkle != null && art.sparkle.Length > 0)
                m.image.sprite = art.sparkle[(int)(age * 8f + m.phase) % art.sparkle.Length];
        }
    }

    void UpdateFox()
    {
        fox.enabled = pose != FoxPose.Hidden;
        Sprite[] frames = pose == FoxPose.Run ? art.foxRun : art.foxIdle;
        float fps = pose == FoxPose.Run ? 10f : 6f;
        Sprite sprite = pose == FoxPose.LookUp ? art.foxLookUp
            : frames != null && frames.Length > 0 ? frames[(int)(Time.time * fps) % frames.Length] : null;
        if (sprite != null)
        {
            fox.sprite = sprite;
            fox.rectTransform.sizeDelta = sprite.rect.size * Px;
        }
        // Whole art pixels, so Foxy doesn't shimmer while walking.
        float x = Mathf.Round(foxX / Px) * Px;
        fox.rectTransform.anchoredPosition = new Vector2(x, GroundY + 64f - 2f * Px);
        foxGlow.rectTransform.anchoredPosition = fox.rectTransform.anchoredPosition;
    }

    void UpdateSubtitle()
    {
        if (titleShown) { subtitle.text = ""; return; }
        float clock = Clock;
        foreach (var cue in OpeningCinematicScript.Narration)
        {
            if (clock < cue.start || clock > cue.end) continue;
            subtitle.text = cue.text;
            float alpha = Mathf.Min(1f, (clock - cue.start) / 0.4f, (cue.end - clock) / 0.4f);
            subtitle.color = WithAlpha(Cream, alpha);
            return;
        }
        subtitle.text = "";
    }

    // =================================================================== spawning

    void SpawnFragment(Vector2 at)
    {
        var rt = NewRect(fragmentLayer, "Fragment", at, new Vector2(20f, 20f) * Px * 0.5f);
        rt.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
        var halo = NewImage(rt, "Light", Glow, Vector2.zero, new Vector2(100f, 100f));
        Art(rt, "Glow", art.fragmentGlow, Vector2.zero, Px * 0.5f);
        Art(rt, "Piece", art.fragment, Vector2.zero, Px * 0.5f);
        rt.localScale = Vector3.zero;
        fragments.Add(new Fragment
        {
            rt = rt,
            halo = halo,
            home = at,
            velocity = new Vector2(Range(-12f, 12f), Range(6f, 16f)),
            phase = Range(0f, 6.28f),
            born = Time.time,
        });
    }

    void SpawnMote(Vector2 at, Vector2 velocity, float life) => SpawnMote(at, velocity, life, FragmentLight);

    void SpawnMote(Vector2 at, Vector2 velocity, float life, Color color)
    {
        var image = Art(moteLayer, "Light", art.sparkle != null && art.sparkle.Length > 0 ? art.sparkle[0] : null, at);
        image.color = Color.clear;
        motes.Add(new Mote { image = image, position = at, velocity = velocity, born = Time.time, life = life,
            phase = Range(0f, 6.28f), color = color });
    }

    Fragment Nearest(Vector2 point)
    {
        Fragment best = null;
        float bestDistance = float.MaxValue;
        foreach (var f in fragments)
        {
            float d = (f.home - point).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = f; }
        }
        return best;
    }

    IEnumerator MoveFragment(Fragment f, Vector2 to, float duration, float scale)
    {
        f.held = true;
        Vector2 from = f.home;
        float fromScale = f.rt.localScale.x;
        yield return Tween(duration, t =>
        {
            f.home = Vector2.Lerp(from, to, t);
            f.rt.localScale = Vector3.one * Mathf.Lerp(fromScale, scale, t);
        });
    }

    IEnumerator PlayFrames(Sprite[] frames, Vector2 at, float fps)
    {
        if (frames == null || frames.Length == 0) yield break;
        var image = Art(moteLayer, "Burst", frames[0], at);
        for (int i = 0; i < frames.Length; i++)
        {
            image.sprite = frames[i];
            yield return new WaitForSeconds(1f / fps);
        }
        Destroy(image.gameObject);
    }

    IEnumerator CameraTo(Vector2 focus, float zoom, float duration)
    {
        Vector2 fromFocus = camFocus;
        float fromZoom = camZoom;
        yield return Tween(duration, t =>
        {
            camFocus = Vector2.Lerp(fromFocus, focus, t);
            camZoom = Mathf.Lerp(fromZoom, zoom, t);
        });
    }

    // =================================================================== building

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        gameObject.AddComponent<GraphicRaycaster>();
        var root = (RectTransform)transform;

        Block(root, "Backdrop", Color.black);
        stage = NewRect(root, "Stage", Vector2.zero, new Vector2(1920f, 1080f));

        // Night sky, back to front: sky (moon + stars), twinkling stars, far clouds, dawn light, near clouds
        sky = Art(stage, "Night Sky", art.nightSky, Vector2.zero);
        sky.color = SkyDark;
        var starLayer = NewRect(stage, "Stars", Vector2.zero, Vector2.zero);
        for (int i = 0; i < 22; i++)
        {
            var image = Art(starLayer, "Star", art.sparkle != null && art.sparkle.Length > 0 ? art.sparkle[0] : null,
                new Vector2(Mathf.Round(Range(-1100f, 1100f) / Px) * Px, Mathf.Round(Range(-40f, 600f) / Px) * Px));
            image.color = Color.clear;
            stars.Add(new Star { image = image, appearAt = 0.8f + i * 0.24f, phase = Range(0f, 6.28f) });
        }
        cloudsFar = Art(stage, "Clouds Far", art.nightCloudsFar, Vector2.zero);
        horizonGlow = NewImage(stage, "Dawn Light", Glow, new Vector2(0f, GroundY + 40f), new Vector2(3000f, 900f));
        horizonGlow.color = Color.clear;
        nearClouds = Group(stage, "Clouds Near Group", 1f, fill: false);
        cloudsNear = Art(nearClouds.transform, "Clouds Near", art.nightCloudsNear, Vector2.zero);

        // The night field: Field ground tiles and wheat, tinted for the night
        foxGlow = NewImage(stage, "Foxy Light", Glow, Vector2.zero, new Vector2(240f, 240f));
        foxGlow.color = Color.clear;
        ground = Group(stage, "Night Field", 0f, fill: false);
        BuildGround(ground.transform, NightGround, NightWheat, 16, sway: false);

        // Scene 2 landscapes
        sunny = new Landscape { group = Group(stage, "Sunny Land", 0f, fill: false) };
        sunny.images.Add(Art(sunny.group.transform, "Back", art.sunnyBack, Vector2.zero, 6f));
        if (art.sunnyMiddle != null)
        {
            float w = art.sunnyMiddle.rect.width * 6f, h = art.sunnyMiddle.rect.height * 6f;
            for (int i = -1; i <= 1; i++)
                sunny.images.Add(Art(sunny.group.transform, "Middle", art.sunnyMiddle, new Vector2(i * w, 150f - h * 0.5f), 6f));
        }
        forest = new Landscape { group = Group(stage, "Forest", 0f, fill: false) };
        forest.images.Add(Art(forest.group.transform, "Back", art.forestBack, Vector2.zero, 6f));
        field = new Landscape { group = Group(stage, "Field", 0f, fill: false) };
        BuildField(field.group.transform, field.images, Vector2.zero, Color.white);

        fragmentLayer = NewRect(stage, "Fragments", Vector2.zero, Vector2.zero);
        fox = NewImage(stage, "Foxy", null, new Vector2(FoxStartX, GroundY), new Vector2(132f, 128f));
        BuildMemories(NewRect(stage, "Memories", Vector2.zero, Vector2.zero));
        moteLayer = NewRect(stage, "Lights", Vector2.zero, Vector2.zero);

        flash = Block(root, "Flash", Color.clear);

        // Letterbox bars: subtitles, the prompt and the skip chevron sit on the bottom one
        topBar = Bar(root, "Top Bar", top: true);
        bottomBar = Bar(root, "Bottom Bar", top: false);
        subtitle = Label(bottomBar, "Subtitle", art.font, "", 48, Vector2.zero, new Vector2(1700f, 60f), Color.clear);

        // Title card
        titleGroup = Group(root, "Title Card", 0f);
        title = Label(titleGroup.transform, "Title", art.font, OpeningCinematicScript.Title, 64, new Vector2(0f, 190f),
            new Vector2(900f, 80f), WithAlpha(Gold, 0f));
        title.rectTransform.localScale = Vector3.one * 2f;
        tagline = Label(titleGroup.transform, "Tagline", art.font, OpeningCinematicScript.Tagline, 48, new Vector2(0f, 90f),
            new Vector2(1400f, 60f), WithAlpha(Cream, 0f));
        prompt = Label(bottomBar, "Continue", art.font, OpeningCinematicScript.Continue, 32, Vector2.zero,
            new Vector2(1200f, 44f), WithAlpha(Cream, 0f));

        BuildSkipArrow();

        fade = Block(root, "Fade", Color.black);
    }

    RectTransform Bar(RectTransform root, string name, bool top)
    {
        var bar = Block(root, name, Color.black).rectTransform;
        bar.anchorMin = new Vector2(0f, top ? 1f : 0f);
        bar.anchorMax = new Vector2(1f, top ? 1f : 0f);
        bar.pivot = new Vector2(0.5f, top ? 1f : 0f);
        bar.sizeDelta = new Vector2(0f, 120f);
        bar.anchoredPosition = Vector2.zero;
        return bar;
    }

    /// A plain pixel ">" at the bottom right: clicking it skips like any key does. The hit area is larger
    /// than the chevron so it is easy to click.
    void BuildSkipArrow()
    {
        skipGroup = Group(bottomBar, "Skip", 1f, fill: false);
        skipGroup.interactable = true;
        skipGroup.blocksRaycasts = true;
        var rt = (RectTransform)skipGroup.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-90f, 0f);

        var hit = NewImage(rt, "Hit Area", null, Vector2.zero, new Vector2(96f, 96f));
        hit.enabled = true;
        hit.color = Color.clear;
        hit.raycastTarget = true;
        skipChevron = Art(rt, "Chevron", CinematicPixelArt.Chevron, Vector2.zero);
        skipChevron.color = Cream;

        var button = hit.gameObject.AddComponent<Button>();
        button.targetGraphic = skipChevron;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.transition = Selectable.Transition.ColorTint;
        button.colors = new ColorBlock
        {
            normalColor = new Color(1f, 1f, 1f, 0.6f),
            highlightedColor = Color.white,
            pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f),
            selectedColor = new Color(1f, 1f, 1f, 0.6f),
            disabledColor = new Color(1f, 1f, 1f, 0.3f),
            colorMultiplier = 1f,
            fadeDuration = 0.1f,
        };
        button.onClick.AddListener(Skip);
    }

    /// A strip of Field ground with wheat on it, across the whole stage.
    void BuildGround(Transform parent, Color groundColor, Color wheatColor, int wheat, bool sway, List<Image> into = null,
        float top = GroundY, float halfWidth = 1400f)
    {
        float tile = 18f * Px;
        for (int i = 0; i < wheat; i++)
        {
            var sprite = i % 3 == 0 ? art.wheatShort : art.wheatTall;
            float x = Mathf.Round(Range(-halfWidth, halfWidth) / tile) * tile;
            var image = Art(parent, "Wheat", sprite, new Vector2(x, top + tile * 0.5f));
            image.color = wheatColor;
            into?.Add(image);
            if (sway) swaying.Add((image.rectTransform, image.rectTransform.anchoredPosition, x * 0.01f));
        }
        for (float x = -halfWidth; x <= halfWidth; x += tile)
            for (int row = 0; row < 7; row++)
            {
                var image = Art(parent, row == 0 ? "Ground" : "Soil", row == 0 ? art.groundTop : art.groundFill,
                    new Vector2(x, top - tile * (row + 0.5f)));
                image.color = groundColor;
                into?.Add(image);
            }
    }

    void BuildField(Transform parent, List<Image> into, Vector2 offset, Color wheatColor)
    {
        if (art.fieldSunset != null)
            foreach (var layer in art.fieldSunset)
                into.Add(Art(parent, "Sunset", layer, offset));
        BuildGround(parent, Color.white, wheatColor, 22, sway: true, into: into);
    }

    // ---- Scene 4: three vague memories side by side over Foxy. Only symbols, never the chapters' clues:
    //      a sketch scrap on torn paper, a flower silhouette, golden wheat silhouettes with glints.

    void BuildMemories(RectTransform parent)
    {
        var sketch = NewMemory(parent, "Memory: Paper", -330f, PaperLight);
        Art(sketch.group.transform, "Paper", CinematicPixelArt.OldPaperSketch(), Vector2.zero);

        var flower = NewMemory(parent, "Memory: Flower", FoxEndX, FlowerLight);
        Art(flower.group.transform, "Flower", CinematicPixelArt.Silhouette(art.rose), Vector2.zero, 5f).color = FlowerLight;

        // The wheat tiles' own stalks, washed in gold (a flat silhouette of these dense clumps reads as a block).
        var wheat = NewMemory(parent, "Memory: Wheat", 410f, Gold);
        Art(wheat.group.transform, "Wheat", art.wheatTall, new Vector2(-30f, 4f)).color = Gold;
        Art(wheat.group.transform, "Wheat", art.wheatShort, new Vector2(34f, -8f)).color = Gold;
        for (int i = 0; i < 6; i++)
        {
            var glint = Art(wheat.group.transform, "Glint", art.sparkle != null && art.sparkle.Length > 0 ? art.sparkle[i % art.sparkle.Length] : null,
                new Vector2(Mathf.Round(Range(-80f, 80f) / Px) * Px, Mathf.Round(Range(-50f, 70f) / Px) * Px));
            glints.Add((glint, i * 1.1f));
        }

        memories = new[] { sketch, flower, wheat };
    }

    Memory NewMemory(RectTransform parent, string name, float x, Color light)
    {
        var group = Group(parent, name, 0f, fill: false);
        var memory = new Memory { group = group, home = new Vector2(x, MemoryY), size = new Vector2(150f, 120f), light = light,
            phase = x * 0.01f };
        group.transform.localPosition = memory.home;
        NewImage(group.transform, "Light", Glow, Vector2.zero, new Vector2(220f, 190f)).color = WithAlpha(light, 0.12f);
        return memory;
    }

    // =================================================================== tween helpers

    void Run(IEnumerator routine) => StartCoroutine(routine);

    IEnumerator Until(float time)
    {
        while (Clock < time) yield return null;
    }

    static IEnumerator Delay(float seconds, IEnumerator then)
    {
        yield return new WaitForSeconds(seconds);
        yield return then;
    }

    static IEnumerator Tween(float duration, Action<float> step, bool ease = true)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            step(ease ? Smooth(t / duration) : t / duration);
            yield return null;
        }
        step(1f);
    }

    float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
}
