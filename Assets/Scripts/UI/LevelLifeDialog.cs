using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class LevelLifeDialog : MonoBehaviour
{
    private const int ReviveCost = 22;
    private const string ReviveHeading = "Don't give up!";
    private const string ReviveMessage = "Use 22 gems to get back in the adventure!";

    [SerializeField] private GameObject overlay;
    [SerializeField] private Text heading;
    [SerializeField] private Text message;
    [SerializeField] private Text leftLabel;
    [SerializeField] private Text rightLabel;
    [SerializeField] private Image reviveCostIcon;
    [SerializeField] private Button leftButton;
    [SerializeField] private Button rightButton;
    [SerializeField] private RectTransform quitPanel;

    private FoxyController player;
    private float previousTimeScale;
    private bool paused;
    private bool gameOver;
    private bool showingBlockedCursor;
    private Texture2D blockedCursor;

    private void Awake()
    {
        leftButton.onClick.AddListener(OnLeft);
        rightButton.onClick.AddListener(OnRight);
        ButtonKey.Back(leftButton);      // Give up / Menu
        ButtonKey.Confirm(rightButton);  // Revive / Restart
        var hover = rightButton.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => OnReviveHover());
        hover.triggers.Add(enter);
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => ResetCursor());
        hover.triggers.Add(exit);
    }

    public void Show(FoxyController foxy)
    {
        if (paused)
            return;

        player = foxy;
        gameOver = false;
        previousTimeScale = Time.timeScale;
        paused = true;
        Time.timeScale = 0f;
        heading.text = ReviveHeading;
        heading.rectTransform.anchoredPosition = Vector2.zero;
        message.text = ReviveMessage;
        message.gameObject.SetActive(true);
        leftLabel.text = "Give up";
        SetRightAction("Revive 22", true);
        rightButton.interactable = GameSession.Gems >= ReviveCost;
        overlay.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(leftButton.gameObject);
    }

    private void OnLeft()
    {
        if (!paused)
            return;

        if (gameOver)
        {
            Navigate(SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainMenu.unity"));
            return;
        }

        gameOver = true;
        ResetCursor();
        MatchQuitLayout();
        heading.text = "You died!";
        heading.fontSize = 96;
        heading.alignment = TextAnchor.MiddleCenter;
        heading.alignByGeometry = true;
        var title = heading.rectTransform;
        title.anchorMin = new Vector2(0.08f, 0.68f);
        title.anchorMax = new Vector2(0.92f, 0.68f);
        title.pivot = new Vector2(0.5f, 0.5f);
        title.sizeDelta = new Vector2(0f, 110f);
        title.anchoredPosition = Vector2.zero;
        message.gameObject.SetActive(false);
        leftLabel.text = "Menu";
        SetRightAction("Restart", false);
        rightButton.interactable = true;
        EventSystem.current?.SetSelectedGameObject(rightButton.gameObject);
    }

    private void OnRight()
    {
        if (!paused)
            return;

        if (gameOver)
        {
            Navigate(gameObject.scene.buildIndex);
            return;
        }

        if (!player.TryRevive(ReviveCost))
            return;

        overlay.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(null);
        ResumeTime();
    }

    private void SetRightAction(string caption, bool showCost)
    {
        rightLabel.text = caption;
        var rect = rightLabel.rectTransform;
        rect.anchoredPosition = new Vector2(showCost ? -24f : 0f, rect.anchoredPosition.y);
        reviveCostIcon.gameObject.SetActive(showCost);
    }

    private void MatchQuitLayout()
    {
        var panel = (RectTransform)heading.transform.parent;
        panel.anchorMin = quitPanel.anchorMin;
        panel.anchorMax = quitPanel.anchorMax;
        panel.sizeDelta = quitPanel.sizeDelta;
        panel.anchoredPosition = quitPanel.anchoredPosition;
        var window = panel.GetComponent<Image>();
        window.sprite = Resources.Load<Sprite>("ShopUI/window_cream");
        window.type = Image.Type.Sliced;
        window.color = Color.white;
        PositionGameOverButton(leftButton, leftLabel, 0.08f, 0.47f, "cream", new Color32(66, 38, 34, 255));
        PositionGameOverButton(rightButton, rightLabel, 0.53f, 0.92f, "wood", new Color32(255, 246, 221, 255));
    }

    private static void PositionGameOverButton(Button button, Text label, float left, float right, string style, Color ink)
    {
        var rect = (RectTransform)button.transform;
        rect.anchorMin = new Vector2(left, 0.15f);
        rect.anchorMax = new Vector2(right, 0.39f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        Sprite Load(string state) => Resources.Load<Sprite>($"ShopUI/button_{style}_{state}");
        button.image.sprite = Load("normal");
        button.image.type = Image.Type.Sliced;
        button.image.color = Color.white;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Load("hover"),
            selectedSprite = Load("hover"),
            pressedSprite = Load("pressed"),
            disabledSprite = Load("disabled")
        };

        var labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.offsetMin = new Vector2(8f, 4f);
        labelRect.offsetMax = new Vector2(-8f, -4f);
        label.fontSize = 48;
        label.alignment = TextAnchor.MiddleCenter;
        label.alignByGeometry = true;
        label.color = ink;
    }

    private void Navigate(int buildIndex)
    {
        if (buildIndex < 0 && buildIndex != gameObject.scene.buildIndex)
            return;

        // Giving up (or restarting) after dying loses the gems collected in this attempt.
        GameSession.DiscardPendingGems();
        ResumeTime();
        SceneReload.Load(buildIndex);
    }

    private void OnReviveHover()
    {
        if (!paused || gameOver || rightButton.interactable)
            return;

        if (blockedCursor == null)
            blockedCursor = CreateBlockedCursor();
        Cursor.SetCursor(blockedCursor, new Vector2(12, 12), CursorMode.Auto);
        showingBlockedCursor = true;
    }

    private static Texture2D CreateBlockedCursor()
    {
        const int size = 24;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Revive Blocked Cursor",
            filterMode = FilterMode.Point
        };
        var pixels = new Color32[size * size];
        var red = new Color32(212, 57, 61, 255);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - 11.5f;
                float dy = y - 11.5f;
                float distance = dx * dx + dy * dy;
                if (distance <= 100 && (distance >= 53 || Mathf.Abs(dx + dy) <= 2))
                    pixels[y * size + x] = red;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private void ResetCursor()
    {
        if (!showingBlockedCursor)
            return;

        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        showingBlockedCursor = false;
    }

    private void OnDisable() => ResetCursor();

    private void OnDestroy()
    {
        ResetCursor();
        if (blockedCursor != null)
            Destroy(blockedCursor);
        ResumeTime();
    }

    private void ResumeTime()
    {
        if (!paused)
            return;

        ResetCursor();
        paused = false;
        Time.timeScale = previousTimeScale;
    }
}
