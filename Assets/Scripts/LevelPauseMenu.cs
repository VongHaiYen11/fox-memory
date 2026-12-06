using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The pause button in the top-right corner of a level (the kit's wood pause button, with a P badge) and P open the Pause
/// window (PauseDialog): Continue, Restart, Quit to menu. Restart and Quit ask "Are you sure?" first, because
/// the gems and puzzle pieces picked up in this attempt are lost.
/// Volume is no longer set here: the main menu's Settings has Music and Sound.
public sealed class LevelPauseMenu : MonoBehaviour
{
    private const string MenuScene = "Assets/Scenes/MainMenu.unity";
    private const string OldVolumeKey = "FoxMemory.Audio.Volume";
    /// 54 px kit button drawn at 4 canvas units per kit pixel (as the Settings close button).
    private const float ButtonSize = 72f;

    /// <summary>The pause button in the top-right corner (used by other UI code to sit next to it).</summary>
    public Button GearButton => gearButton;

    // The old scene-built pause window; only the button is still used, the window stays hidden.
    [SerializeField] private GameObject dialog;
    [SerializeField] private Button gearButton;
    [SerializeField] private Button muteButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button menuButton;
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Image speakerIcon;
    [SerializeField] private Sprite soundIcon;
    [SerializeField] private Sprite mutedIcon;
    [SerializeField] private CanvasGroup settingsControls;
    [SerializeField] private QuitConfirmation confirmation;
    [SerializeField] private Text confirmationPrompt;
    [SerializeField] private Text confirmationLabel;

    private PauseDialog pause;
    /// The game was paused by some window last frame: an Esc that just closed that window must not open this one.
    private bool pausedLastFrame;

    /// The old pause slider saved a master volume; with the slider gone a low saved value would leave the game
    /// quiet for good, so it is cleared.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetOldVolume()
    {
        AudioListener.volume = 1f;
        if (PlayerPrefs.HasKey(OldVolumeKey))
        {
            PlayerPrefs.DeleteKey(OldVolumeKey);
            PlayerPrefs.DeleteKey("FoxMemory.Audio.LastAudibleVolume");
            PlayerPrefs.Save();
        }
    }

    private void Awake()
    {
        if (dialog != null)
            dialog.SetActive(false);
        pause = gameObject.AddComponent<PauseDialog>();
        MakePauseButton();
        KeyPrompt.AddBadge((RectTransform)gearButton.transform, "p");
        gearButton.onClick.AddListener(Open);
    }

    private void MakePauseButton()
    {
        var normal = Resources.Load<Sprite>("ShopUI/btn_pause_wood_normal");
        if (normal == null)
            return;

        gearButton.name = "Pause Button";
        var image = gearButton.image;
        image.sprite = normal;
        image.type = Image.Type.Simple;
        image.color = Color.white;
        image.preserveAspect = true;
        var rect = (RectTransform)gearButton.transform;
        var center = rect.anchoredPosition - Vector2.Scale(rect.sizeDelta, rect.pivot - new Vector2(0.5f, 0.5f));
        rect.sizeDelta = new Vector2(ButtonSize, ButtonSize);
        rect.anchoredPosition = center + Vector2.Scale(rect.sizeDelta, rect.pivot - new Vector2(0.5f, 0.5f));
        foreach (Transform child in rect)
            child.gameObject.SetActive(false);   // the old gear icon, if it was a child (the P badge comes after)

        var hover = Resources.Load<Sprite>("ShopUI/btn_pause_wood_hover");
        gearButton.transition = Selectable.Transition.SpriteSwap;
        gearButton.spriteState = new SpriteState
        {
            highlightedSprite = hover,
            selectedSprite = normal,
            pressedSprite = Resources.Load<Sprite>("ShopUI/btn_pause_wood_pressed"),
            disabledSprite = normal,
        };
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (pause.IsOpen)
        {
            // X goes back like P (from "Are you sure?" to Pause, from Pause to the game); Space is Continue.
            if (kb.pKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame) pause.Back();
            else if (kb.spaceKey.wasPressedThisFrame) pause.Continue();
            return;
        }
        if (!kb.pKey.wasPressedThisFrame)   // only P opens it (not Esc)
            return;
        if (pause.IsOpen)
            pause.Back();
        else if (!pausedLastFrame)
            Open();
    }

    private void LateUpdate() => pausedLastFrame = Time.timeScale <= 0 || pause.IsOpen;

    private void Open()
    {
        if (pause.IsOpen || Time.timeScale <= 0)
            return;   // another window (hint, shop, Helper) already has the game paused

        EventSystem.current?.SetSelectedGameObject(null);
        int menu = SceneUtility.GetBuildIndexByScenePath(MenuScene);
        pause.Show(IsStoryChapter(), () => Navigate(gameObject.scene.buildIndex), () => Navigate(menu));
    }

    private static bool IsStoryChapter() => FindAnyObjectByType<StoryChapterFinish>() != null;

    private static void Navigate(int sceneIndex)
    {
        if (sceneIndex < 0 && sceneIndex != SceneManager.GetActiveScene().buildIndex)
            return;

        // Restarting or quitting a chapter forfeits the gems picked up in this attempt; an Endless run keeps them.
        if (IsStoryChapter())
            GameSession.DiscardPendingGems();
        else
            GameSession.BankLevelGems();
        SceneReload.Load(sceneIndex);
    }
}
