using System.IO;
using UnityEditor;
using UnityEngine;

/// Fox Memory > Copy Shop UI Sprites
/// Copies the Cozy Pixel UI Kit sprites the runtime shop needs into Assets/Resources/ShopUI,
/// where ShopUI loads them with Resources.Load. The copies keep point filtering and get 9-slice
/// borders (window 18 px, slots/buttons 9 px at the 48 px scale).
/// Safe to run again: existing copies keep their sprite IDs, so references stay valid.
public static class ShopUISetup
{
    const string Target = "Assets/Resources/ShopUI";
    const string Kit = "Assets/UIPacks/Cozy-Pixel-UI-Kit-v1.2/Cozy_Pixel_UI_Kit_v1.2/Sizes/48px/Sprites/";

    static readonly (string source, string name, int border)[] Sprites =
    {
        (Kit + "icons/icon_cart.png", "icon_cart", 0),
        (Kit + "icons/icon_close.png", "icon_close", 0),
        (Kit + "icons/icon_gem.png", "icon_gem", 0),
        (Kit + "frames/window_cream.png", "window_cream", 18),
        (Kit + "frames/slot_cream_normal.png", "slot_cream_normal", 9),
        (Kit + "frames/slot_cream_selected.png", "slot_cream_selected", 9),
        (Kit + "buttons_text/button_cream_normal.png", "button_cream_normal", 9),
        (Kit + "buttons_text/button_cream_hover.png", "button_cream_hover", 9),
        (Kit + "buttons_text/button_cream_pressed.png", "button_cream_pressed", 9),
        (Kit + "buttons_text/button_cream_disabled.png", "button_cream_disabled", 9),
        (Kit + "icons/icon_potion_red.png", "item_redpotion", 0),
        (Kit + "icons/icon_potion_green.png", "item_greenpotion", 0),
        (Kit + "icons/icon_shield.png", "item_shield", 0),
        (Kit + "icons/icon_sword.png", "item_sword", 0),
        (Kit + "icons/icon_shield.png", "fx_shield", 0),
        (Kit + "icons/icon_sword.png", "fx_sword", 0),
    };

    [MenuItem("Fox Memory/Copy Shop UI Sprites")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[ShopUI] Exit Play Mode first.");
            return;
        }

        Directory.CreateDirectory(Target);

        foreach (var (source, name, border) in Sprites)
        {
            if (!File.Exists(source))
            {
                Debug.LogWarning($"[ShopUI] {source} not found, skipping {name}.");
                continue;
            }

            string destination = $"{Target}/{name}.png";
            File.Copy(source, destination, true);
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceUpdate);
            Configure(destination, border);
        }

        // The HUD's pixel font, so the shop matches the rest of the game.
        const string font = "Assets/Fonts/bitmap/Monogram Bitmap.fontsettings";
        if (File.Exists(font))
        {
            string destination = $"{Target}/{Path.GetFileName(font)}";
            File.Copy(font, destination, true);
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceUpdate);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[ShopUI] Sprites are in {Target}.");
    }

    static void Configure(string path, int border)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.spriteBorder = border > 0 ? new Vector4(border, border, border, border) : Vector4.zero;
        importer.SaveAndReimport();
    }
}
