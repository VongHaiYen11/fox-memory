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
        if (overlay.activeSelf)
            return;

        int distance = DistanceMeters;
        var scores = EndlessLeaderboard.Record(distance, out bool newBest);
        int gems = GameSession.PendingGems;
        resultText.text = $"Distance: {distance} m\n" +
            $"Best: {scores[0]} m" + (newBest ? "  -  New record!" : "") +
            (gems > 0 ? $"\nGems: +{gems}" : "");
        GameSession.BankLevelGems();   // Endless gems are kept: they go into the same wallet as the chapters'

        distanceText.transform.parent.gameObject.SetActive(false);   // with its frame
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

        // On a kit text field (no outline: it smudges the bitmap letters together).
        var plate = new GameObject("Distance Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        plate.rectTransform.SetParent(canvasGo.transform, false);
        plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = plate.rectTransform.pivot = new Vector2(0.5f, 1f);
        plate.rectTransform.anchoredPosition = new Vector2(0f, -18f);
        plate.rectTransform.sizeDelta = new Vector2(340f, 48f);
        plate.sprite = Resources.Load<Sprite>("ShopUI/textfield_cream");
        plate.type = Image.Type.Sliced;
        plate.pixelsPerUnitMultiplier = 1.5f;   // 2 canvas units per kit pixel, like the HUD
        plate.raycastTarget = false;
        distanceText = Label(plate.transform, "Distance", "Distance: 0 m", 48, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(322, 48));
        distanceText.alignByGeometry = true;

        overlay = new GameObject("Endless Game Over", typeof(RectTransform), typeof(Image));
        var dim = overlay.GetComponent<Image>();
        dim.rectTransform.SetParent(canvasGo.transform, false);
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
        dim.color = new Color32(14, 9, 11, 185);

        var panel = Frame(overlay.transform, "Game Over", "window_cream", Vector2.zero, new Vector2(628, 344));
        var center = new Vector2(0.5f, 0.5f);
        Label(panel.rectTransform, "Title", "Game Over", 80, center, new Vector2(0, 112), new Vector2(520, 76));
        resultText = Label(panel.rectTransform, "Result", "", 48, center, new Vector2(0, 21), new Vector2(554, 104));
        AddButton(panel.rectTransform, "Main Menu", -142, () =>
            Navigate(SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainMenu.unity")));
        AddButton(panel.rectTransform, "Restart", 142, Restart);
        Label(panel.rectTransform, "Hint", "Enter / Space to restart", 32, center, new Vector2(0, -135), new Vector2(480, 37));

        overlay.SetActive(false);
        AutoRunToggle.EnsureEventSystem();
    }

    void AddButton(Transform parent, string title, float x, System.Action action)
    {
        var size = new Vector2(239, 58);
        var image = Frame(parent, title, "button_cream_normal", new Vector2(x, -78), size);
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
