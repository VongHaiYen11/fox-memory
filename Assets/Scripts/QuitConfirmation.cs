using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class QuitConfirmation : MonoBehaviour
{
    [SerializeField] private GameObject dialog;
    [SerializeField] private Button cancelButton;
    [SerializeField] private Button menuQuitButton;
    [SerializeField] private CanvasGroup menuButtons;

    private Color cancelColor;

    public void Show()
    {
        cancelColor = cancelButton.image.color;
        menuButtons.interactable = false;
        dialog.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(cancelButton.gameObject);
    }

    public void Cancel()
    {
        SetCancelHovered(false);
        dialog.SetActive(false);
        menuButtons.interactable = true;
        EventSystem.current?.SetSelectedGameObject(menuQuitButton.gameObject);
    }

    public void SetCancelHovered(bool hovered)
    {
        cancelButton.image.color = hovered
            ? Color.Lerp(cancelColor, new Color(0.9f, 0.65f, 0.4f, cancelColor.a), 0.5f)
            : cancelColor;
    }

    public void Confirm()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
