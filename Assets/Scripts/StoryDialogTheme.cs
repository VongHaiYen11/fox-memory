using UnityEngine;

internal readonly struct StoryDialogTheme
{
    private readonly string variant;
    private readonly Sprite panel;
    private readonly Color ink;

    internal StoryDialogTheme(int chapter, Sprite panel, Color ink)
    {
        variant = chapter == 1 ? "wood" : chapter == 2 ? "mint" : "cream";
        this.panel = panel;
        this.ink = ink;
    }

    internal Color Ink => ink.a > 0 ? ink : new Color32(66, 38, 34, 255);
    internal Color MutedInk => Color.Lerp(Ink, Color.white, 0.25f);

    internal Sprite Load(string name)
    {
        if (name == "window_cream" && panel != null)
            return panel;

        if (variant != null && variant != "cream" && name.Contains("_cream"))
        {
            var themed = Resources.Load<Sprite>("ShopUI/" + name.Replace("_cream", "_" + variant));
            if (themed != null)
                return themed;
        }
        return Resources.Load<Sprite>("ShopUI/" + name);
    }
}
