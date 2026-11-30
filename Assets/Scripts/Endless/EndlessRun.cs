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
    public float maxSpeedBonus = 0.35f;

    [Header("Game over")]
    public float gameOverDelay = 1.2f;

    const string BestKey = "FoxMemory.Endless.BestDistance";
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

    public float SpeedMultiplier { get; private set; } = 1f;
    public int DistanceMeters => spawner != null ? spawner.DistanceMeters : 0;
    public static int BestDistanceMeters => Mathf.FloorToInt(PlayerPrefs.GetFloat(BestKey, 0f));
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
                distanceText.text = $"Distance: {shownDistance} m";
            }
            return;
        }

        var keyboard = Keyboard.current;
        if (overlay.activeSelf && Time.unscaledTime - overSince > 0.4f && keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            Restart();
    }

    void OnDied()
    {
        if (over) return;
        over = true;
        spawner.RecordDistance();
        Invoke(nameof(ShowGameOver), gameOverDelay);
    }

    void ShowGameOver()
    {
        bool newBest = DistanceMeters > BestDistanceMeters;
        if (newBest)
        {
            PlayerPrefs.SetFloat(BestKey, DistanceMeters);
            PlayerPrefs.Save();
        }

        resultText.text = $"Distance: {DistanceMeters} m\n" +
            $"Best: {BestDistanceMeters} m" + (newBest ? "  -  New record!" : "") + "\n" +
            $"Cherries: {GameSession.Cherries}    Gems found: {GameSession.PendingGems}";
        GameSession.DiscardPendingGems();
        distanceText.gameObject.SetActive(false);
        canvas.sortingOrder = 340;
        overlay.SetActive(true);
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        paused = true;
        overSince = Time.unscaledTime;
        EventSystem.current?.SetSelectedGameObject(null);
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

        distanceText = Label(canvasGo.transform, "Distance", "Distance: 0 m", 48, new Vector2(0.5f, 1f),
            new Vector2(0, -18), new Vector2(322, 49));
        distanceText.color = Color.white;
        var outline = distanceText.gameObject.AddComponent<Outline>();
        outline.effectColor = Ink;
        outline.effectDistance = new Vector2(2f, -2f);

        overlay = new GameObject("Endless Game Over", typeof(RectTransform), typeof(Image));
        var dim = overlay.GetComponent<Image>();
        dim.rectTransform.SetParent(canvasGo.transform, false);
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
        dim.color = new Color32(14, 9, 11, 185);

        var panel = Frame(overlay.transform, "Game Over", "window_cream", Vector2.zero, new Vector2(628, 398));
        var center = new Vector2(0.5f, 0.5f);
        Label(panel.rectTransform, "Title", "Game Over", 80, center, new Vector2(0, 134), new Vector2(520, 76));
        resultText = Label(panel.rectTransform, "Result", "", 48, center, new Vector2(0, 29), new Vector2(554, 128));
        Label(panel.rectTransform, "Gem Note", "Gems found are not banked.", 32, center, new Vector2(0, -60), new Vector2(530, 38));
        AddButton(panel.rectTransform, "Main Menu", -142, () =>
            Navigate(SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainMenu.unity")));
        AddButton(panel.rectTransform, "Restart", 142, Restart);
        Label(panel.rectTransform, "Hint", "Enter / Space to restart", 32, center, new Vector2(0, -166), new Vector2(480, 37));

        overlay.SetActive(false);
        AutoRunToggle.EnsureEventSystem();
    }

    void AddButton(Transform parent, string title, float x, System.Action action)
    {
        var size = new Vector2(239, 58);
        var image = Frame(parent, title, "button_cream_normal", new Vector2(x, -117), size);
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
        Label(image.transform, "Label", title, 48, new Vector2(0.5f, 0.5f), Vector2.zero, size);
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
