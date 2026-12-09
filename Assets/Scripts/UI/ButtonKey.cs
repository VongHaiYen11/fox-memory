using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// The app-wide key scheme for window buttons: Space presses the main button, X the Back / Close / No button
/// (Esc also works, without a badge; Enter presses whichever button is selected, through the EventSystem). The key shows as a slate badge on the button's top-right corner
/// (KeyPrompt.AddBadge), like P / B / H on the corner buttons.
///
/// A key only presses its button while the button is usable and on top: a window covered by another one (the
/// Helper's dialog, a confirm box) doesn't react. Space and X are ignored while a text field is being typed in.
public sealed class ButtonKey : MonoBehaviour
{
    /// Ignore the key press that opened the window (e.g. the Space that pressed the button before it).
    const float OpenDelay = 0.15f;

    Button button;
    Key[] keys;
    bool whileTyping;
    float shownAt;
    static readonly List<RaycastResult> hits = new List<RaycastResult>();

    /// Main button: Space.
    public static ButtonKey Confirm(Button button) => Add(button, "space", false, Key.Space);

    /// Back / Close / No: X (and Esc).
    public static ButtonKey Back(Button button) => Add(button, "x", false, Key.X, Key.Escape);

    /// Any other key, e.g. R for Restart. whileTyping: the key works even while a text field is focused
    /// (only for keys that can't be typed, like Enter and Esc).
    public static ButtonKey Add(Button button, string badge, bool whileTyping, params Key[] keys)
    {
        if (button == null) return null;
        var existing = button.GetComponent<ButtonKey>();
        if (existing != null && existing.badgeImage != null) Destroy(existing.badgeImage.gameObject);
        var shortcut = existing != null ? existing : button.gameObject.AddComponent<ButtonKey>();
        shortcut.button = button;
        shortcut.keys = keys;
        shortcut.whileTyping = whileTyping;
        shortcut.shownAt = Time.unscaledTime;
        if (badge != null) shortcut.badgeImage = KeyPrompt.AddBadge((RectTransform)button.transform, badge);
        return shortcut;
    }

    Image badgeImage;

    void OnEnable() => shownAt = Time.unscaledTime;

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || keys == null || button == null || !button.IsInteractable()) return;
        if (Time.unscaledTime - shownAt < OpenDelay) return;

        bool pressed = false;
        foreach (var key in keys)
            if (kb[key].wasPressedThisFrame) { pressed = true; break; }
        if (!pressed || (!whileTyping && Typing()) || !OnTop()) return;

        // Like a click: the pressed look, then onClick.
        var events = EventSystem.current;
        if (events != null)
            ExecuteEvents.Execute(button.gameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
        else
            button.onClick.Invoke();
    }

    static bool Typing()
    {
        var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        var field = selected ? selected.GetComponent<InputField>() : null;
        return field != null && field.isFocused;
    }

    /// True when no other window is drawn over the button's middle: the topmost UI hit there is the button itself
    /// or something on the button's own canvas.
    bool OnTop()
    {
        var events = EventSystem.current;
        if (events == null) return true;
        var rect = (RectTransform)button.transform;
        var canvas = button.GetComponentInParent<Canvas>();
        var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(rect.rect.center));
        hits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = screen }, hits);
        if (hits.Count == 0) return true;
        var top = hits[0].gameObject.transform;
        if (top.IsChildOf(button.transform)) return true;
        var topCanvas = top.GetComponentInParent<Canvas>();
        return canvas != null && topCanvas != null && topCanvas.rootCanvas == canvas.rootCanvas;
    }
}
