using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// AUTO RUN button (top-right of the screen, built at runtime like GameHUD) and keyboard shortcut.
/// While it is on, Foxy runs forward by themselves and can't go back (FoxyController.autoRun); Jump still works.
/// Press it again (or the shortcut) to get normal control back. The choice is remembered between runs.
/// ChunkSpawner adds this to the Endless scene; it can also be put on any object in a level scene.
public class AutoRunToggle : MonoBehaviour
{
    public FoxyController player;
    [Tooltip("Keyboard key that switches Auto Run on / off.")]
    public Key shortcut = Key.R;
    [Tooltip("Start the next run with Auto Run as it was last time.")]
    public bool rememberChoice = true;

    const string PrefKey = "FoxMemory.AutoRun";
    const string Art = "ShopUI/";
    static readonly Color OnColor = new Color32(181, 227, 171, 255);

    Image background;
    Text label;

    void Start()
    {
        if (!player) player = FindAnyObjectByType<FoxyController>();
        if (!player) { Debug.LogWarning("[AutoRunToggle] No Foxy in the scene."); enabled = false; return; }
        EnsureEventSystem();
        BuildButton();
        Set(rememberChoice && PlayerPrefs.GetInt(PrefKey, 0) == 1);
    }

    void Update()
    {
        var kb = Keyboard.current;
        // Not while paused: R is Restart in the Pause window.
        if (kb != null && shortcut != Key.None && Time.timeScale > 0f && kb[shortcut].wasPressedThisFrame) Toggle();
    }

    public void Toggle()
    {
        if (player != null && !player.IsDead && Time.timeScale > 0f)
            Set(!player.autoRun);
    }

    public void Set(bool on)
    {
        if (!player) return;
        player.autoRun = on;
        if (rememberChoice) PlayerPrefs.SetInt(PrefKey, on ? 1 : 0);
        if (label) label.text = on ? $"Auto Run: On ({shortcut})" : $"Auto Run: Off ({shortcut})";
        if (background) background.color = on ? OnColor : Color.white;
    }

    // ------------------------------------------------------------------ UI
    void BuildButton()
    {
        var canvasGo = new GameObject("Auto Run Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 101;   // above the HUD counters
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 1f;

        var buttonGo = new GameObject("Auto Run Button", typeof(RectTransform), typeof(Image), typeof(Button));
        var rt = (RectTransform)buttonGo.transform;
        rt.SetParent(canvasGo.transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -72f);
        rt.sizeDelta = new Vector2(210f, 44f);
        background = buttonGo.GetComponent<Image>();
        background.sprite = Resources.Load<Sprite>(Art + "button_cream_normal");
        background.type = Image.Type.Sliced;

        var button = buttonGo.GetComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Resources.Load<Sprite>(Art + "button_cream_hover"),
            pressedSprite = Resources.Load<Sprite>(Art + "button_cream_pressed")
        };
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() =>
        {
            Toggle();
            // Don't keep the button selected: Space (Jump) would "press" it again.
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        });

        label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.rectTransform.SetParent(rt, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 32;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color32(43, 28, 25, 255);
        label.raycastTarget = false;
        label.gameObject.AddComponent<BitmapTextPixelScale>();
        // Its key as a slate badge on the top-right corner, like P / B / H on the other corner buttons.
        if (shortcut == Key.R) KeyPrompt.AddBadge(rt, "r");
    }

    /// Clicking a UI button needs an EventSystem; the game scenes don't have one, so make it here.
    public static void EnsureEventSystem()
    {
        if (EventSystem.current || FindAnyObjectByType<EventSystem>()) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();   // mouse / touch clicks
    }
}
