using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class EndlessRun : MonoBehaviour
{
    public ChunkSpawner spawner;
    public FoxyController player;

    [Header("Speed ramp")]
    public bool speedRamp = true;
    public float speedGainPer100m = 0.02f;
    public float maxSpeedBonus = 0.5f;   // +50% at most: reached at 2,500 m with +2% per 100 m

    [Header("Milestones")]
    [Tooltip("A short pop under the distance every this many metres.")]
    public int milestoneEvery = 100;

    [Header("Game over")]
    [Tooltip("Real seconds of slow motion after Foxy falls, before the Game Over panel.")]
    public float gameOverDelay = 1.2f;
    [Range(0.05f, 1f)] public float slowMotion = 0.35f;

    const string Art = "ShopUI/";
    static readonly Color Ink = new Color32(43, 28, 25, 255);

    float baseSpeed;
    bool over;
    float overSince;
    bool leaving;
    bool paused;
    float previousTimeScale;
    int shownDistance = -1;
    Text distanceText;
    GameObject overlay;
    Canvas canvas;
    Text resultText;
    Font font;
    RectTransform plate, panel;
    Image dim;
    RectTransform milestone;
    CanvasGroup milestoneGroup;
    Text milestoneText, milestoneSpeedText;
    float milestoneShownAt = -100f, plateKickAt = -100f;
    int nextMilestone;
    bool countingUp;

    public float SpeedMultiplier { get; private set; } = 1f;
    public int DistanceMeters => spawner != null ? spawner.DistanceMeters : 0;
    public static int BestDistanceMeters
    {
        get
        {
            var scores = EndlessLeaderboard.Read();
            return scores.Count == 0 ? 0 : scores[0];
        }
    }
    public bool IsOver => over;

    void Start()
    {
        if (!spawner) spawner = FindAnyObjectByType<ChunkSpawner>();
        if (!player) player = FindAnyObjectByType<FoxyController>();
        if (!spawner || !player)
        {
            Debug.LogWarning("[EndlessRun] Needs the ChunkSpawner and Foxy.");
            enabled = false;
            return;
        }

        baseSpeed = player.runSpeed;
        player.keepSpeedOnSlopes = true;
        player.reloadOnDeath = false;
        player.Died += OnDied;
        font = Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        nextMilestone = Mathf.Max(1, milestoneEvery);
        BuildUI();
    }

    void OnDestroy()
    {
        if (player) player.Died -= OnDied;
        ResumeTime();
    }

    void Update()
    {
        if (!over)
        {
            if (speedRamp)
            {
                SpeedMultiplier = 1f + Mathf.Min(maxSpeedBonus, spawner.Distance / 100f * speedGainPer100m);
                player.runSpeed = baseSpeed * SpeedMultiplier;
            }
            if (shownDistance != DistanceMeters)
            {
                shownDistance = DistanceMeters;
                SetDistanceLabel(shownDistance);
            }
            if (milestoneEvery > 0 && DistanceMeters >= nextMilestone)
            {
                ShowMilestone(nextMilestone);
                while (nextMilestone <= DistanceMeters) nextMilestone += milestoneEvery;
            }
            AnimateMilestone();
            return;
        }
        AnimateMilestone();

        var keyboard = Keyboard.current;
        // Space (Restart) and X (Main Menu) are the buttons' own keys (ButtonKey); Enter also restarts.
        if (overlay.activeSelf && !countingUp && Time.unscaledTime - overSince > 0.4f && keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            Restart();
    }

    // ------------------------------------------------------------------ milestones
    void ShowMilestone(int metres)
    {
        milestoneText.text = $"{metres} m";
        bool faster = speedRamp && SpeedMultiplier < 1f + maxSpeedBonus - 0.001f;
        milestoneSpeedText.gameObject.SetActive(faster);
        milestone.sizeDelta = new Vector2(220f, faster ? 84f : 52f);
        milestoneShownAt = plateKickAt = Time.unscaledTime;
        GameAudio.Play(Sfx.Coin);
    }

    void AnimateMilestone()
    {
        // The distance frame gives a little bounce...
        float k = Time.unscaledTime - plateKickAt;
        float s = 1f + 0.14f * Mathf.Exp(-k * 9f) * Mathf.Cos(k * 22f);
        plate.localScale = new Vector3(s, s, 1f);

        // ...and the milestone drops in under it, stays a moment, then fades.
        float t = Time.unscaledTime - milestoneShownAt;
        const float inTime = 0.2f, stay = 1.6f, outTime = 0.4f;
        bool on = t < inTime + stay + outTime && !overlay.activeSelf;
        if (milestone.gameObject.activeSelf != on) milestone.gameObject.SetActive(on);
        if (!on) return;
        float a = t < inTime ? t / inTime : t > inTime + stay ? 1f - (t - inTime - stay) / outTime : 1f;
        milestoneGroup.alpha = a;
        milestone.anchoredPosition = new Vector2(0f, -76f + (1f - Mathf.Clamp01(t / inTime)) * 14f);
    }

    // ------------------------------------------------------------------ game over
    void OnDied()
    {
        if (over) return;
        over = true;
        spawner.RecordDistance();
        // A moment of slow motion while Foxy falls, then the panel.
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        paused = true;
        Time.timeScale = previousTimeScale * slowMotion;
        CameraFollow2D.ShakeMain(0.2f, 0.3f);
        StartCoroutine(GameOverAfterSlowMotion());
    }

    IEnumerator GameOverAfterSlowMotion()
    {
        yield return new WaitForSecondsRealtime(gameOverDelay);
        ShowGameOver();
    }

    void ShowGameOver()
    {
        if (overlay.activeSelf)
            return;

        int distance = DistanceMeters;
        var scores = EndlessLeaderboard.Record(distance, out bool newBest);
        int gems = GameSession.PendingGems;
        GameSession.BankLevelGems();   // Endless gems are kept: they go into the same wallet as the chapters'

        distanceText.transform.parent.gameObject.SetActive(false);   // with its frame
        milestone.gameObject.SetActive(false);
        canvas.sortingOrder = 340;
        overlay.SetActive(true);
        Time.timeScale = 0f;
        overSince = Time.unscaledTime;
        EventSystem.current?.SetSelectedGameObject(null);
        StartCoroutine(RevealResult(distance, scores[0], newBest, gems));
    }

    /// The panel pops in, the distance counts up, then the best (and gems) appear; a new record bursts gems.
    IEnumerator RevealResult(int distance, int best, bool newBest, int gems)
    {
        countingUp = true;
        var dimColor = dim.color;
        const float popTime = 0.25f;
        for (float t = 0f; t < popTime; t += Time.unscaledDeltaTime)
        {
            float k = t / popTime;
            dim.color = new Color(dimColor.r, dimColor.g, dimColor.b, dimColor.a * k);
            float s = Mathf.LerpUnclamped(0.8f, 1f, 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f));
            panel.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        dim.color = dimColor;
        panel.localScale = Vector3.one;

        float countTime = Mathf.Clamp(distance / 400f, 0.4f, 1.1f);
        for (float t = 0f; t < countTime; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / countTime, 3f);
            resultText.text = $"{Mathf.RoundToInt(distance * k)} m";
            yield return null;
        }
        resultText.text = $"{distance} m\n" +
            $"Best: {best} m" + (newBest ? "  -  New record!" : "") +
            (gems > 0 ? $"\nGems: +{gems}" : "");
        countingUp = false;
        overSince = Time.unscaledTime;

        if (newBest && distance > 0)
        {
            GameAudio.Play(Sfx.PowerUp);
            StartCoroutine(GemBurst());
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                float s = 1f + 0.08f * Mathf.Sin(t / 0.5f * Mathf.PI);
                resultText.rectTransform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            resultText.rectTransform.localScale = Vector3.one;
        }
    }

    IEnumerator GemBurst()
    {
        var hud = FindAnyObjectByType<GameHUD>();
        var sprite = hud ? hud.gemIcon : null;
        if (!sprite) yield break;
        var gems = new List<(RectTransform rt, Image img, Vector2 vel)>();
        for (int i = 0; i < 16; i++)
        {
            var img = new GameObject("Gem", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.rectTransform.SetParent(panel, false);
            img.rectTransform.anchoredPosition = new Vector2(0f, 112f);
            img.rectTransform.sizeDelta = new Vector2(28f, 28f);
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            float a = Mathf.Lerp(20f, 160f, i / 15f) * Mathf.Deg2Rad;
            gems.Add((img.rectTransform, img, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(380f, 620f)));
        }
        const float life = 1.1f;
        for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < gems.Count; i++)
            {
                var g = gems[i];
                g.vel.y -= 1300f * dt;
                var p = g.rt.anchoredPosition + g.vel * dt;
                g.rt.anchoredPosition = new Vector2(Mathf.Round(p.x / 2f) * 2f, Mathf.Round(p.y / 2f) * 2f);
                g.img.color = new Color(1f, 1f, 1f, Mathf.Clamp01((life - t) / 0.35f));
                gems[i] = g;
            }
            yield return null;
        }
        foreach (var g in gems) if (g.rt) Destroy(g.rt.gameObject);
    }

    public void Restart() => Navigate(gameObject.scene.buildIndex);

    void Navigate(int buildIndex)
    {
        if (leaving || buildIndex < 0)
            return;

        leaving = true;
        ResumeTime();
        SceneManager.LoadScene(buildIndex);
    }

    void ResumeTime()
    {
        if (!paused)
            return;

        paused = false;
        Time.timeScale = previousTimeScale;
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("Endless Run Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 102;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // On a kit text field (no outline: it smudges the bitmap letters together).
        var plate = new GameObject("Distance Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        plate.rectTransform.SetParent(canvasGo.transform, false);
        plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = plate.rectTransform.pivot = new Vector2(0.5f, 1f);
        plate.rectTransform.anchoredPosition = new Vector2(0f, -18f);
        plate.rectTransform.sizeDelta = new Vector2(0f, 48f);
        plate.sprite = Resources.Load<Sprite>("ShopUI/textfield_cream");
        plate.type = Image.Type.Sliced;
        plate.pixelsPerUnitMultiplier = 1.5f;   // 2 canvas units per kit pixel, like the HUD
        plate.raycastTarget = false;
        this.plate = plate.rectTransform;
        distanceText = Label(plate.transform, "Distance", "0 m", 48, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(0f, 48f));
        distanceText.alignByGeometry = true;
        SetDistanceLabel(0);

        // Milestone pop under the distance: "100 m", and "Faster!" while the speed is still going up.
        var pop = new GameObject("Milestone", typeof(RectTransform), typeof(Image), typeof(CanvasGroup)).GetComponent<Image>();
        milestone = pop.rectTransform;
        milestone.SetParent(canvasGo.transform, false);
        milestone.anchorMin = milestone.anchorMax = milestone.pivot = new Vector2(0.5f, 1f);
        milestone.sizeDelta = new Vector2(220f, 84f);
        pop.sprite = Resources.Load<Sprite>("ShopUI/textfield_mint");
        pop.type = Image.Type.Sliced;
        pop.pixelsPerUnitMultiplier = 1.5f;
        pop.raycastTarget = false;
        milestoneGroup = pop.GetComponent<CanvasGroup>();
        milestoneGroup.blocksRaycasts = false;
        var mint = new Color32(31, 74, 53, 255);
        milestoneText = Label(milestone, "Metres", "100 m", 48, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(200, 48));
        milestoneText.alignByGeometry = true;
        milestoneText.color = mint;
        milestoneSpeedText = Label(milestone, "Faster", "Faster!", 32, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(200, 32));
        milestoneSpeedText.alignByGeometry = true;
        milestoneSpeedText.color = new Color32(42, 106, 76, 255);
        milestone.gameObject.SetActive(false);

        overlay = new GameObject("Endless Game Over", typeof(RectTransform), typeof(Image));
        dim = overlay.GetComponent<Image>();
        dim.rectTransform.SetParent(canvasGo.transform, false);
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
        dim.color = new Color32(14, 9, 11, 185);

        var panelImage = Frame(overlay.transform, "Game Over", "window_cream", Vector2.zero, new Vector2(628, 344));
        panel = panelImage.rectTransform;
        var center = new Vector2(0.5f, 0.5f);
        Label(panel, "Title", "Game Over", 80, center, new Vector2(0, 90), new Vector2(520, 76));
        resultText = Label(panel, "Result", "", 48, center, new Vector2(0, -1), new Vector2(554, 104));
        ButtonKey.Back(AddButton(panel, "Main Menu", -142, () =>
            Navigate(SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainMenu.unity"))));
        ButtonKey.Confirm(AddButton(panel, "Restart", 142, Restart));

        overlay.SetActive(false);
        AutoRunToggle.EnsureEventSystem();
    }

    Button AddButton(Transform parent, string title, float x, System.Action action)
    {
        var size = new Vector2(239, 58);
        var image = Frame(parent, title, "button_cream_normal", new Vector2(x, -100), size);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Resources.Load<Sprite>(Art + "button_cream_hover"),
            pressedSprite = Resources.Load<Sprite>(Art + "button_cream_pressed")
        };
        button.onClick.AddListener(() => action());
        var label = Label(image.transform, "Label", title, 48, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        label.alignByGeometry = true;
        return button;
    }

    void SetDistanceLabel(int meters)
    {
        distanceText.text = $"{meters} m";
        float width = Mathf.Ceil(distanceText.preferredWidth);
        distanceText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width + 4f);
        plate.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width + 28f);
    }

    static Image Frame(Transform parent, string name, string sprite, Vector2 position, Vector2 size)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(parent, false);
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        image.sprite = Resources.Load<Sprite>(Art + sprite);
        image.type = Image.Type.Sliced;
        return image;
    }

    Text Label(Transform parent, string name, string text, int size, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.rectTransform.SetParent(parent, false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = anchor;
        label.rectTransform.pivot = new Vector2(0.5f, anchor.y);
        label.rectTransform.anchoredPosition = pos;
        label.rectTransform.sizeDelta = box;
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Ink;
        label.text = text;
        label.raycastTarget = false;
        label.gameObject.AddComponent<BitmapTextPixelScale>().SetWrapAtPixelSize(true);
        return label;
    }
}
