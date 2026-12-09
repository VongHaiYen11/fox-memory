using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// The shop's two small windows, in the chapter's dialog style:
///   - Bought: "Purchase successful!" with the item, and "Later" (back to the shop; the item waits in the hotbar
///     under its number key) or "Use now".
///   - Use (number key 1-4 or a click on a hotbar slot): the item, what it does and how many are left, with
///     "Cancel" (key X) and "Use" (key Y); each key is shown small on its button's top-right corner.
public sealed class SkillDialog : ChapterChallengeDialog
{
    private bool open, useKeys;
    private float shownAt;
    private ButtonPressShift yesPress, noPress;
    private Action yes, no;

    public bool IsOpen => open;

    internal void ShowBought(int slot, string itemName, Sprite icon, Action useNow, Action later)
    {
        if (!Begin("Purchase Successful")) return;
        var panel = Frame(page, "Window", "window_cream", 0, 0, 900, 600).rectTransform;
        Label(panel, "Title", "Purchase successful!", 80, 0, 210, 820, 100);
        Icon(panel, icon, 120);
        Label(panel, "Message", $"You bought a {itemName}.\nPress {slot + 1} to use it at any time.", 48, 0, -40, 820, 120);
        Buttons(panel, 600, "Later", "Use now", later, useNow, keys: false);
    }

    internal void ShowUse(int slot, string itemName, string description, int count, Sprite icon, Action use, Action cancel)
    {
        if (!Begin("Use Item")) return;
        var panel = Frame(page, "Window", "window_cream", 0, 0, 1000, 640).rectTransform;
        Label(panel, "Title", itemName, 80, 0, 230, 900, 100);
        Icon(panel, icon, 146);
        Label(panel, "Usage", description, 48, 0, -10, 880, 130);
        Label(panel, "Count", count == 1 ? "This is your last one." : $"You have {count}.", 32, 0, -100, 880, 40)
            .color = MutedInk;
        Buttons(panel, 640, "Cancel", "Use", cancel, use, keys: true);
    }

    private bool Begin(string title)
    {
        if (open || !TryOpen(title)) return false;
        open = true;
        shownAt = Time.unscaledTime;
        NewPage(title);
        return true;
    }

    private void Icon(RectTransform panel, Sprite sprite, float y)
    {
        var image = Rect("Icon", panel, 0, y, 0, 0).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        // 48 px kit icon at 2 canvas units per sprite pixel (6 per kit pixel)
        image.rectTransform.sizeDelta = sprite != null ? sprite.rect.size * 2f : new Vector2(72f, 72f);
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    /// Cream "no" button on the left, wood "yes" button on the right (selected). With keys, X and Space prompts on
    /// their top-right corners (the app-wide scheme, see ButtonKey), and the keys work.
    private const float ButtonHeight = 84f, EdgePadding = 64f;   // space between the buttons and the window's edge

    private void Buttons(RectTransform panel, float windowHeight, string noTitle, string yesTitle, Action onNo,
        Action onYes, bool keys)
    {
        float y = -windowHeight * 0.5f + EdgePadding + ButtonHeight * 0.5f;
        no = onNo;
        yes = onYes;
        useKeys = keys;
        noPress = PressButton(panel, "No", noTitle, -210, y, "cream", () => Finish(no), keys ? "x" : null);
        yesPress = PressButton(panel, "Yes", yesTitle, 210, y, "wood", () => Finish(yes), keys ? "space" : null);
        EventSystem.current?.SetSelectedGameObject(yesPress.gameObject);
    }

    private ButtonPressShift PressButton(RectTransform panel, string name, string title, float x, float y,
        string color, Action act, string key)
    {
        ButtonPressShift press = null;
        // Ignores the first moment: the Enter that opened the window (e.g. buying in the shop) must not also press it.
        var button = MakeButton(panel, name, title, 48, x, y, 360, ButtonHeight, () =>
        {
            if (Time.unscaledTime - shownAt > 0.15f) press.PressThen(act);
        }, color, exactColor: true);
        press = button.gameObject.AddComponent<ButtonPressShift>();
        if (key != null)
            // Slate key (3 units per kit pixel) inside the top-right corner, clear of the button's edge.
            KeyPrompt.Add((RectTransform)button.transform, key, Vector2.one, new Vector2(-12f, -10f),
                Vector2.one, 3f, "slate");
        return press;
    }

    private void Finish(Action then)
    {
        if (!open) return;
        open = false;
        Close();   // game time back on first
        then?.Invoke();
    }

    private void Update()
    {
        if (!open || Time.unscaledTime - shownAt < 0.15f) return;
        var kb = Keyboard.current;
        if (kb == null) return;
        if (useKeys && kb.spaceKey.wasPressedThisFrame) yesPress.PressThen(() => Finish(yes));
        else if ((useKeys && kb.xKey.wasPressedThisFrame) || kb.escapeKey.wasPressedThisFrame)
            noPress.PressThen(() => Finish(no));
    }
}
