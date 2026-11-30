using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class LevelPauseMenu : MonoBehaviour
{
    private const string VolumeKey = "FoxMemory.Audio.Volume";
    private const string UnmutedVolumeKey = "FoxMemory.Audio.LastAudibleVolume";

    /// <summary>The gear button in the top-right corner (used by other UI code to sit next to it).</summary>
    public Button GearButton => gearButton;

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

    private bool paused;
    private bool volumeChanged;
    private float previousTimeScale;
    private float lastAudibleVolume;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadVolume()
    {
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1));
    }

    private void Awake()
    {
        lastAudibleVolume = Mathf.Clamp(PlayerPrefs.GetFloat(UnmutedVolumeKey, 1), 0.01f, 1);
        gearButton.onClick.AddListener(Open);
        muteButton.onClick.AddListener(ToggleMute);
        closeButton.onClick.AddListener(Continue);
        restartButton.onClick.AddListener(() => ConfirmNavigation(restartButton, gameObject.scene.buildIndex,
            "Restart this level?", "Restart"));
        menuButton.onClick.AddListener(() => ConfirmNavigation(menuButton,
            SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainMenu.unity"),
            "Quit this level?", "Quit"));
        volumeSlider.onValueChanged.AddListener(percent => SetVolume(percent / 100f));
        RefreshVolume();
    }

    private void Open()
    {
        if (paused || Time.timeScale <= 0)
            return;

        previousTimeScale = Time.timeScale;
        paused = true;
        Time.timeScale = 0;
        gearButton.interactable = false;
        dialog.SetActive(true);
        RefreshVolume();
        EventSystem.current?.SetSelectedGameObject(closeButton.gameObject);
    }

    private void Continue()
    {
        if (!paused)
            return;

        ResumeTime();
        dialog.SetActive(false);
        gearButton.interactable = true;
        EventSystem.current?.SetSelectedGameObject(gearButton.gameObject);
        SaveVolume();
    }

    private void Navigate(int sceneIndex)
    {
        if (!paused || sceneIndex < 0)
            return;

        // Restarting or quitting mid-level forfeits the gems picked up in this attempt.
        GameSession.DiscardPendingGems();
        ResumeTime();
        SaveVolume();
        SceneManager.LoadScene(sceneIndex);
    }

    private void ConfirmNavigation(Button source, int sceneIndex, string prompt, string caption)
    {
        if (!paused || sceneIndex < 0 || confirmation.gameObject.activeSelf)
            return;

        confirmationPrompt.text = prompt;
        confirmationLabel.text = caption;
        confirmation.ShowFor(source, settingsControls, () => Navigate(sceneIndex));
    }

    private void ToggleMute()
    {
        SetVolume(AudioListener.volume > 0 ? 0 : lastAudibleVolume);
    }

    private void SetVolume(float volume)
    {
        AudioListener.volume = Mathf.Clamp01(volume);
        if (AudioListener.volume > 0)
            lastAudibleVolume = AudioListener.volume;
        volumeChanged = true;
        RefreshVolume();
    }

    private void RefreshVolume()
    {
        volumeSlider.SetValueWithoutNotify(Mathf.RoundToInt(AudioListener.volume * 100));
        speakerIcon.sprite = AudioListener.volume > 0 ? soundIcon : mutedIcon;
    }

    private void SaveVolume()
    {
        if (!volumeChanged)
            return;

        PlayerPrefs.SetFloat(VolumeKey, AudioListener.volume);
        PlayerPrefs.SetFloat(UnmutedVolumeKey, lastAudibleVolume);
        PlayerPrefs.Save();
        volumeChanged = false;
    }

    private void ResumeTime()
    {
        if (!paused)
            return;

        paused = false;
        Time.timeScale = previousTimeScale;
    }

    private void OnDestroy()
    {
        ResumeTime();
        SaveVolume();
    }
}
