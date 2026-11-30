using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The Endless Mode run itself (ChunkSpawner adds it to the Endless scene):
///   - Distance counter at the top of the screen (1 world unit = 1 m, from ChunkSpawner.Distance).
///   - Speed ramp: Foxy's Run Speed grows smoothly with distance (+speedGainPer100m per 100 m, at most +maxSpeedBonus).
///     Everything based on Run Speed follows: Auto Run, the double jump's forward boost.
///   - Game Over: when Foxy dies (last heart lost or fell into a pit) the level is NOT reloaded at once; a panel shows
///     distance, best distance (saved), cherries and gems, with Restart (button, Enter or Space).
public class EndlessRun : MonoBehaviour
{
    public ChunkSpawner spawner;
    public FoxyController player;

    [Header("Speed ramp")]
    public bool speedRamp = true;
    [Tooltip("Run Speed gained every 100 m, as a share of the starting speed (0.02 = +2%).")]
    public float speedGainPer100m = 0.02f;
    [Tooltip("The ramp stops here (0.35 = never faster than +35%).")]
    public float maxSpeedBonus = 0.35f;

    [Header("Game over")]
    [Tooltip("Seconds between Foxy's death and the Game Over panel (the fall / hurt pose plays first).")]
    public float gameOverDelay = 1.2f;

    const string BestKey = "FoxMemory.Endless.BestDistance";
    static readonly Color Ink = new Color(0.17f, 0.11f, 0.22f, 1f);

    float baseSpeed;
    bool over;
    float overSince;
    Text distanceText;
    GameObject panel;
    Text resultText;
    Font font;

    /// Current speed multiplier (1 = starting speed).
    public float SpeedMultiplier { get; private set; } = 1f;
    public bool IsOver => over;

    void Start()
    {
        if (!spawner) spawner = FindAnyObjectByType<ChunkSpawner>();
        if (!player) player = FindAnyObjectByType<FoxyController>();
        if (!spawner || !player) { Debug.LogWarning("[EndlessRun] Needs the ChunkSpawner and Foxy."); enabled = false; return; }
        baseSpeed = player.runSpeed;
        player.reloadOnDeath = false;
        player.Died += OnDied;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildUI();
    }

    void OnDestroy()
    {
        if (player) player.Died -= OnDied;
    }

    void Update()
    {
        if (!over)
        {
            float d = spawner.Distance;
            if (speedRamp)
            {
                SpeedMultiplier = 1f + Mathf.Min(maxSpeedBonus, d / 100f * speedGainPer100m);
                player.runSpeed = baseSpeed * SpeedMultiplier;
            }
            distanceText.text = $"{d:0} m";
            return;
        }
        // Restart from the keyboard too (not at once, so a jump pressed while dying doesn't skip the panel).
        var kb = Keyboard.current;
        if (panel.activeSelf && Time.unscaledTime - overSince > 0.4f && kb != null &&
            (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            Restart();
    }

    void OnDied()
    {
        if (over) return;
        over = true;
        Invoke(nameof(ShowGameOver), gameOverDelay);
    }

    void ShowGameOver()
    {
        float distance = spawner.Distance;
        float best = PlayerPrefs.GetFloat(BestKey, 0f);
        bool newBest = distance > best;
        if (newBest) { best = distance; PlayerPrefs.SetFloat(BestKey, best); PlayerPrefs.Save(); }
        resultText.text = $"Distance  {distance:0} m\n" +
                          (newBest ? "NEW BEST!" : $"Best  {best:0} m") + "\n" +
                          $"Cherries  {GameSession.Cherries}    Gems  {GameSession.Gems}";
        distanceText.gameObject.SetActive(false);
        panel.SetActive(true);
        overSince = Time.unscaledTime;
    }

    public void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

    // ------------------------------------------------------------------ UI (built at runtime, like GameHUD)
    void BuildUI()
    {
        var canvasGo = new GameObject("Endless Run Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 102;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 1f;
        var root = canvasGo.transform;

        distanceText = Label(root, "Distance", "0 m", 34, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(300f, 50f));

        // Game Over panel (hidden until Foxy dies).
        panel = new GameObject("Game Over", typeof(RectTransform), typeof(Image));
        var prt = (RectTransform)panel.transform;
        prt.SetParent(root, false);
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = new Vector2(560f, 360f);
        panel.GetComponent<Image>().color = new Color(Ink.r, Ink.g, Ink.b, 0.85f);
        Label(prt, "Title", "GAME OVER", 56, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(520f, 70f));
        resultText = Label(prt, "Result", "", 30, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(520f, 140f));

        var buttonGo = new GameObject("Restart", typeof(RectTransform), typeof(Image), typeof(Button));
        var brt = (RectTransform)buttonGo.transform;
        brt.SetParent(prt, false);
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0f);
        brt.anchoredPosition = new Vector2(0f, 28f);
        brt.sizeDelta = new Vector2(260f, 58f);
        buttonGo.GetComponent<Image>().color = new Color(0.25f, 0.62f, 0.32f, 1f);
        var button = buttonGo.GetComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(Restart);
        Label(brt, "Label", "RESTART", 30, new Vector2(0.5f, 0.5f), Vector2.zero, brt.sizeDelta).raycastTarget = false;
        Label(prt, "Hint", "Enter / Space", 18, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(300f, 24f));

        panel.SetActive(false);
        AutoRunToggle.EnsureEventSystem();
    }

    Text Label(Transform parent, string name, string text, int size, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        t.rectTransform.SetParent(parent, false);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = anchor;
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = box;
        t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.text = text;
        var outline = t.gameObject.AddComponent<Outline>();
        outline.effectColor = Ink;
        outline.effectDistance = new Vector2(2f, -2f);
        return t;
    }
}
