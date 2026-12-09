using System;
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
    private Action confirmAction;
    private bool keysAdded;

    public void ShowFor(Button returnButton, CanvasGroup controls, Action action)
    {
        menuQuitButton = returnButton;
        menuButtons = controls;
        confirmAction = action;
        Show();
    }

    public void Show()
    {
        cancelColor = cancelButton.image.color;
        if (!keysAdded)
        {
            // The app-wide keys: X cancels, Space confirms (the dialog's "Quit" button).
            keysAdded = true;
            ButtonKey.Back(cancelButton);
            foreach (var button in dialog.GetComponentsInChildren<Button>(true))
                if (button.name == "Quit") ButtonKey.Confirm(button);
        }
        menuButtons.interactable = false;
        dialog.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(cancelButton.gameObject);
    }

    public void Cancel()
    {
        confirmAction = null;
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
        if (!dialog.activeSelf)
            return;

        if (confirmAction != null)
        {
            var action = confirmAction;
            Cancel();
            action();
            return;
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
