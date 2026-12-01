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
        public Sprite photo;
    }

    [Serializable]
    private sealed class LevelPreview
    {
        public string title;
        public string description;
        public Sprite photo;
        public Sprite lockedPhoto;
        public string scenePath;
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
    [SerializeField] private Image previewCard;
    [SerializeField] private Button previousChapterButton;
    [SerializeField] private Button nextChapterButton;
    [SerializeField] private LevelPreview[] storyLevels;

    private int selectedIndex;
    private int previewIndex;
    private int playLabelSize;
    private bool hasOpened;

    public void Show()
    {
        if (!hasOpened && storyLevels.Length > 0)
        {
            previewIndex = Mathf.Min(StoryProgress.LatestUnlocked, storyLevels.Length) - 1;
            hasOpened = true;
        }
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

    public void ShowLeaderboard()
    {
        if (!menuButtons.interactable)
            return;

        var canvas = menuButtons.GetComponentInParent<Canvas>();
        if (canvas == null)
            return;

        var previousSelection = EventSystem.current?.currentSelectedGameObject;
        menuButtons.interactable = false;
        EndlessLeaderboardPanel.Show(canvas.transform, () =>
        {
            menuButtons.interactable = true;
            EventSystem.current?.SetSelectedGameObject(previousSelection);
        });
    }

    public void Previous() => Move(-1);
    public void Next() => Move(1);
    public void PreviousLevel() => MovePreview(-1);
    public void NextLevel() => MovePreview(1);

    public void StartSelected()
    {
        int buildIndex = GetSelectedBuildIndex();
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
        if (playLabelSize == 0)
            playLabelSize = startLabel.fontSize;
        bool showPreview = IsStory || mode.photo != null;
        storyPreview.SetActive(showPreview);
        previousChapterButton.gameObject.SetActive(IsStory);
        nextChapterButton.gameObject.SetActive(IsStory);
        var previewRect = (RectTransform)storyPreview.transform;
        float columnCenter = showPreview ? 1f - (previewRect.anchorMin.x + previewRect.anchorMax.x) / 2f : 0.5f;
        CenterColumn((RectTransform)modeTitle.transform.parent, columnCenter);
        if (IsStory)
            RefreshPreview();
        else
        {
            if (showPreview)
            {
                previewTitle.text = $"Best distance: {EndlessRun.BestDistanceMeters} m";
                previewDescription.text = "Set a new record before you run out of hearts.";
                UpdatePreviewPhoto(mode.photo, false);
            }
            RefreshPlayButton();
        }
    }

    private static void CenterColumn(RectTransform rect, float center)
    {
        float halfWidth = (rect.anchorMax.x - rect.anchorMin.x) / 2f;
        rect.anchorMin = new Vector2(center - halfWidth, rect.anchorMin.y);
        rect.anchorMax = new Vector2(center + halfWidth, rect.anchorMax.y);
    }

    private void MovePreview(int direction)
    {
        if (!IsStory)
            return;

        previewIndex = (previewIndex + direction + storyLevels.Length) % storyLevels.Length;
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        var level = storyLevels[previewIndex];
        bool locked = !StoryProgress.IsUnlocked(previewIndex + 1);
        previewTitle.text = level.title;
        previewDescription.text = level.description;
        UpdatePreviewPhoto(locked ? level.lockedPhoto : level.photo, locked);
        RefreshPlayButton();
    }

    private void UpdatePreviewPhoto(Sprite photo, bool locked)
    {
        previewCard.color = locked ? new Color32(213, 213, 213, 255) : new Color32(255, 248, 226, 255);
        previewPhoto.sprite = photo;
        previewPhoto.enabled = photo != null;
        photoPlaceholder.SetActive(photo == null);
    }

    private bool IsStory => selectedIndex == 0 && storyLevels.Length > 0;

    private void RefreshPlayButton()
    {
        bool available = GetSelectedBuildIndex() >= 0;
        startButton.interactable = available;
        startLabel.text = available ? "Play" : IsStory ? "Locked" : "Coming Soon";
        startLabel.fontSize = available ? playLabelSize : Mathf.Min(48, playLabelSize);
    }

    private int GetSelectedBuildIndex()
    {
        if (IsStory && !StoryProgress.IsUnlocked(previewIndex + 1))
            return -1;

        string path = IsStory ? storyLevels[previewIndex].scenePath : modes[selectedIndex].scenePath;
        return string.IsNullOrEmpty(path) ? -1 : SceneUtility.GetBuildIndexByScenePath(path);
    }
}
