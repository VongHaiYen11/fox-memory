using UnityEngine;
using UnityEngine.UI;

/// Small builders for the opening cinematic's canvas. Everything in the cinematic is a UI element on one
/// 1920 x 1080 canvas, so "the camera" is just the Stage rect being moved and scaled.
public static class CinematicUI
{
    /// Canvas units per art pixel for the night sky, the Field set, Foxy and the tiles
    /// (576 px wide art -> 2304 units, a little wider than the 1920 screen so the camera can drift).
    public const float Px = 4f;

    public static RectTransform NewRect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    /// A rect that fills its parent.
    public static RectTransform Fill(Transform parent, string name)
    {
        var rt = NewRect(parent, name, Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        return rt;
    }

    public static Image NewImage(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
    {
        var image = NewRect(parent, name, position, size).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        image.enabled = sprite != null;
        return image;
    }

    /// A sprite drawn at `scale` canvas units per sprite pixel (its own size, no stretching).
    public static Image Art(Transform parent, string name, Sprite sprite, Vector2 position, float scale = Px)
    {
        var size = sprite != null ? sprite.rect.size * scale : Vector2.zero;
        return NewImage(parent, name, sprite, position, size);
    }

    /// A flat colour block (letterbox bars, fades, the flash).
    public static Image Block(Transform parent, string name, Color color)
    {
        var image = Fill(parent, name).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// Monogram bitmap text: only at 32 / 48 / 64, no outline or shadow, snapped to whole pixels.
    public static Text Label(Transform parent, string name, Font font, string text, int size, Vector2 position,
        Vector2 box, Color color)
    {
        var label = NewRect(parent, name, position, box).gameObject.AddComponent<Text>();
        label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.gameObject.AddComponent<BitmapTextPixelScale>();
        return label;
    }

    public static CanvasGroup Group(Transform parent, string name, float alpha = 1f, bool fill = true)
    {
        var rt = fill ? Fill(parent, name) : NewRect(parent, name, Vector2.zero, Vector2.zero);
        var group = rt.gameObject.AddComponent<CanvasGroup>();
        group.alpha = alpha;
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    static Sprite glow;

    /// A soft round light in a few hard steps (not a smooth gradient), so it sits with the pixel art.
    /// White: tint it with Image.color.
    public static Sprite Glow
    {
        get
        {
            if (glow != null) return glow;
            const int size = 128;
            const int steps = 6;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Cinematic Glow",
            };
            var pixels = new Color32[size * size];
            float centre = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre)) / (size * 0.5f);
                float light = Mathf.Clamp01(1f - d);
                light = Mathf.Ceil(light * light * steps) / steps;   // banded falloff
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(light * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            glow = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            glow.name = "Cinematic Glow";
            return glow;
        }
    }

    /// Ease in and out, 0..1.
    public static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    public static Color WithAlpha(Color color, float alpha) { color.a = alpha; return color; }
}
