using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GameModePicker : MonoBehaviour
{
    [Serializable]
    private sealed class Mode
    {
        public string title;
        public string description;
        public string scenePath;
    }

    [Serializable]
    private sealed class LevelPreview
    {
        public string title;
        public string description;
        public Sprite photo;
    }

    [SerializeField] private CanvasGroup menuButtons;
    [SerializeField] private Button menuPlayButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button startButton;
    [SerializeField] private Text modeTitle;
    [SerializeField] private Text modeDescription;
    [SerializeField] private Text startLabel;
    [SerializeField] private Mode[] modes;
    [SerializeField] private GameObject storyPreview;
    [SerializeField] private Image previewPhoto;
    [SerializeField] private GameObject photoPlaceholder;
    [SerializeField] private Text previewTitle;
    [SerializeField] private Text previewDescription;
    [SerializeField] private LevelPreview[] storyLevels;

    private int selectedIndex;
    private int previewIndex;

    public void Show()
    {
        menuButtons.interactable = false;
        gameObject.SetActive(true);
        Refresh();
        EventSystem.current?.SetSelectedGameObject(
            startButton.interactable ? startButton.gameObject : nextButton.gameObject);
    }

    public void Close()
    {
        gameObject.SetActive(false);
        menuButtons.interactable = true;
        EventSystem.current?.SetSelectedGameObject(menuPlayButton.gameObject);
    }

    public void Previous() => Move(-1);
    public void Next() => Move(1);
    public void PreviousLevel() => MovePreview(-1);
    public void NextLevel() => MovePreview(1);

    public void StartSelected()
    {
        int buildIndex = GetBuildIndex(modes[selectedIndex]);
        if (buildIndex >= 0)
            SceneManager.LoadScene(buildIndex);
    }

    private void Move(int direction)
    {
        selectedIndex = (selectedIndex + direction + modes.Length) % modes.Length;
        Refresh();
    }

    private void Refresh()
    {
        var mode = modes[selectedIndex];
        modeTitle.text = mode.title;
        modeDescription.text = mode.description;
        startButton.interactable = GetBuildIndex(mode) >= 0;
        startLabel.text = startButton.interactable ? "Play" : "Coming Soon";
        bool showPreview = selectedIndex == 0 && storyLevels.Length > 0;
        storyPreview.SetActive(showPreview);
        if (showPreview)
            RefreshPreview();
    }

    private void MovePreview(int direction)
    {
        if (!storyPreview.activeSelf)
            return;

        previewIndex = (previewIndex + direction + storyLevels.Length) % storyLevels.Length;
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        var level = storyLevels[previewIndex];
        previewTitle.text = level.title;
        previewDescription.text = level.description;
        previewPhoto.sprite = level.photo;
        previewPhoto.enabled = level.photo != null;
        photoPlaceholder.SetActive(level.photo == null);
    }

    private static int GetBuildIndex(Mode mode)
    {
        return string.IsNullOrEmpty(mode.scenePath)
            ? -1
            : SceneUtility.GetBuildIndexByScenePath(mode.scenePath);
    }
}
