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
    public static Image Add(RectTransform parent, string key, Vector2 anchor, Vector2 position, Vector2 pivot,
        float unitsPerKitPixel = 2f)
    {
        var sprite = Resources.Load<Sprite>("ShopUI/key_" + key + "_wood");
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
        return image;
    }

    /// Width the prompt for `key` is drawn at.
    public static float Width(string key, float unitsPerKitPixel = 2f)
    {
        var sprite = Resources.Load<Sprite>("ShopUI/key_" + key + "_wood");
        return (sprite != null ? sprite.rect.width / EditionScale : 14f) * unitsPerKitPixel;
    }
}
