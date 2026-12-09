using UnityEngine;

/// Tiny pixel-art pieces the opening cinematic makes at runtime instead of new image files:
/// the ">" skip chevron, the vague memory sketch on old paper, and glowing silhouettes of existing sprites.
/// All point-filtered, drawn at CinematicUI.Px canvas units per pixel like the rest of the art.
public static class CinematicPixelArt
{
    static Sprite chevron;

    /// A plain pixel-art ">" (7 x 11 px, 2 px thick strokes), white: tint it with Image.color.
    public static Sprite Chevron
    {
        get
        {
            if (chevron != null) return chevron;
            const int w = 7, h = 11;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int d = Mathf.Abs(y - h / 2);          // 0 at the tip row
                for (int x = 5 - d; x <= 6 - d; x++)
                    if (x >= 0) pixels[y * w + x] = new Color32(255, 255, 255, 255);
            }
            chevron = Make(pixels, w, h, "Cinematic Chevron");
            return chevron;
        }
    }

    /// A small torn scrap of old paper with a few broken, wandering pencil strokes: it suggests "a drawing"
    /// without showing any recognisable shape (the real drawing is a puzzle clue in Chapter 1).
    public static Sprite OldPaperSketch()
    {
        const int w = 36, h = 26;
        var random = new System.Random(11);
        var pixels = new Color32[w * h];
        var paper = new Color32(226, 206, 160, 255);
        var stain = new Color32(204, 180, 132, 255);
        var ink = new Color32(118, 94, 72, 200);

        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1;
            bool torn = (w - 1 - x) + (h - 1 - y) < 7;              // the top-right corner is torn away
            if (torn || edge && random.NextDouble() < 0.45) continue;  // ragged edges
            pixels[y * w + x] = random.NextDouble() < 0.06 ? stain : paper;
        }

        // Two faint, broken strokes: wavy lines that fade in and out, never closing into a figure.
        for (int x = 4; x < 30; x++)
        {
            if ((x / 3) % 3 == 2) continue;                          // gaps: the memory is incomplete
            int y = 15 + Mathf.RoundToInt(Mathf.Sin(x * 0.45f) * 2f);
            pixels[y * w + x] = ink;
        }
        for (int x = 7; x < 24; x++)
        {
            if (x % 5 == 0 || x is > 13 and < 17) continue;
            int y = 8 + Mathf.RoundToInt(Mathf.Cos(x * 0.3f) * 1.5f);
            pixels[y * w + x] = ink;
        }
        for (int i = 0; i < 5; i++)                                   // stray pencil dots
            pixels[random.Next(4, 18) * w + random.Next(4, 30)] = ink;

        return Make(pixels, w, h, "Cinematic Old Paper");
    }

    /// The shape of `source` as one flat white silhouette (no details), with a soft 2 px pixel halo around it.
    /// Works on textures that are not CPU-readable (copies through a render texture).
    public static Sprite Silhouette(Sprite source)
    {
        if (source == null) return null;
        var rect = source.textureRect;
        int sw = Mathf.RoundToInt(rect.width), sh = Mathf.RoundToInt(rect.height);
        var texture = source.texture;

        // Copy just the sprite's part of the texture (it may sit in a sheet) into a render texture of its own
        // size, then read that whole: reading a sub-rect of a full-size copy flips rows on some graphics APIs.
        var temporary = RenderTexture.GetTemporary(sw, sh, 0, RenderTextureFormat.ARGB32);
        temporary.filterMode = FilterMode.Point;
        var scale = new Vector2(rect.width / texture.width, rect.height / texture.height);
        var offset = new Vector2(rect.x / texture.width, rect.y / texture.height);
        Graphics.Blit(texture, temporary, scale, offset);
        var previous = RenderTexture.active;
        RenderTexture.active = temporary;
        var read = new Texture2D(sw, sh, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, sw, sh), 0, 0);
        read.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(temporary);
        var src = read.GetPixels32();
        Object.Destroy(read);

        const int ring = 2;
        int w = sw + ring * 2, h = sh + ring * 2;
        var pixels = new Color32[w * h];
        bool Core(int x, int y) => x >= 0 && y >= 0 && x < sw && y < sh && src[y * sw + x].a > 128;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int cx = x - ring, cy = y - ring;
            if (Core(cx, cy)) { pixels[y * w + x] = new Color32(255, 255, 255, 255); continue; }
            int nearest = 99;
            for (int dy = -ring; dy <= ring; dy++)
            for (int dx = -ring; dx <= ring; dx++)
                if (Core(cx + dx, cy + dy)) nearest = Mathf.Min(nearest, Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)));
            if (nearest <= ring)
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)(nearest == 1 ? 110 : 45));
        }
        return Make(pixels, w, h, source.name + " Silhouette");
    }

    static Sprite Make(Color32[] pixels, int w, int h, string name)
    {
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = name,
        };
        texture.SetPixels32(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
        sprite.name = name;
        return sprite;
    }
}
