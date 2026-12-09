using UnityEngine;
using UnityEngine.UI;

/// Keyboard key prompts from the Cozy Pixel UI Kit (wood style, 48 px edition in Resources/ShopUI),
/// used wherever the UI tells the player which key to press, instead of writing the key name as text.
public static class KeyPrompt
{
    /// Kit pixels per sprite pixel in the 48 px edition.
    const float EditionScale = 3f;

    /// Adds `key_<key>_wood` (key = "1".."4", "q", "e", "space", "tab", "shift", "enter", ...) under `parent`.
    /// `unitsPerKitPixel` sets the drawn size: 2 matches 32 pt bitmap text, 3 matches 48 pt.
    /// `style` is the kit colour: "wood" (default) or "slate" (the small corner badges on buttons and the hotbar).
    public static Image Add(RectTransform parent, string key, Vector2 anchor, Vector2 position, Vector2 pivot,
        float unitsPerKitPixel = 2f, string style = "wood")
    {
        var sprite = Resources.Load<Sprite>("ShopUI/key_" + key + "_" + style);
        var image = new GameObject("Key " + key, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = image.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = sprite != null ? sprite.rect.size / EditionScale * unitsPerKitPixel : new Vector2(14f, 14f) * unitsPerKitPixel;
        image.sprite = sprite;
        image.raycastTarget = false;
        image.enabled = sprite != null;
        if (sprite == null && key == "o")
        {
            image.sprite = Resources.Load<Sprite>("ShopUI/button_" + style + "_normal");
            image.type = Image.Type.Sliced;
            image.enabled = image.sprite != null;

            var label = new GameObject("Letter O", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            var labelRect = label.rectTransform;
            labelRect.SetParent(rt, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.down * (0.5f * unitsPerKitPixel);
            label.font = Resources.Load<Font>("ShopUI/Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = Mathf.RoundToInt(16f * unitsPerKitPixel);
            label.alignment = TextAnchor.MiddleCenter;
            label.alignByGeometry = true;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = "O";
            label.raycastTarget = false;
        }
        return image;
    }

    /// The key that works a corner button (P pause, B shop, H controls guide, 1-4 hotbar, Space / X in windows: see ButtonKey): a slate
    /// key on the button's top-right corner, the same size on screen whatever the canvas's reference height.
    public static Image AddBadge(RectTransform button, string key)
    {
        var scaler = button.GetComponentInParent<UnityEngine.UI.CanvasScaler>();
        float units = scaler != null ? scaler.referenceResolution.y / 1080f : 1f;
        float scale = 3f * units;   // 3 canvas units per kit pixel on a 1080-high canvas
        var badge = Add(button, key, Vector2.one, new Vector2(-8f, -6f) * units, new Vector2(0.5f, 0.5f), scale, "slate");
        badge.transform.SetAsLastSibling();
        return badge;
    }

    /// Width the prompt for `key` is drawn at.
    public static float Width(string key, float unitsPerKitPixel = 2f)
    {
        var sprite = Resources.Load<Sprite>("ShopUI/key_" + key + "_wood");
        return (sprite != null ? sprite.rect.width / EditionScale : 14f) * unitsPerKitPixel;
    }
}
