using UnityEngine;

/// The items a chapter asks the player to collect, independent of the shop stock.
public enum CollectibleKind
{
    Secret = 0,      // unknown / hidden item -> question mark
    Puzzle = 1,
    Rose = 2,
    WateringCan = 3,
    Hourglass = 4,
}

/// Maps scene objects to collectible kinds and provides their display data.
public static class LevelCollectibles
{
    /// Reads a collectible's identity from its object name and sprite name.
    /// Anything unrecognised is treated as a secret item.
    public static CollectibleKind Identify(string objectName, string spriteName = null)
    {
        string haystack = ((objectName ?? "") + " " + (spriteName ?? "")).ToLowerInvariant();

        if (haystack.Contains("puzzle")) return CollectibleKind.Puzzle;
        if (haystack.Contains("rose")) return CollectibleKind.Rose;
        if (haystack.Contains("watering")) return CollectibleKind.WateringCan;
        if (haystack.Contains("hourglass")) return CollectibleKind.Hourglass;

        return CollectibleKind.Secret;
    }

    public static string DisplayName(CollectibleKind kind) => kind switch
    {
        CollectibleKind.Puzzle => "Puzzle piece",
        CollectibleKind.Rose => "Rose",
        CollectibleKind.WateringCan => "Watering Can",
        CollectibleKind.Hourglass => "Hourglass",
        _ => "Secret item",
    };

    /// Sprite name inside Assets/Resources/ShopUI (no extension).
    public static string SpriteName(CollectibleKind kind) => kind switch
    {
        CollectibleKind.Puzzle => "item_puzzle",
        CollectibleKind.Rose => "item_rose",
        CollectibleKind.WateringCan => "item_wateringcan",
        CollectibleKind.Hourglass => "item_hourglass",
        _ => "icon_question",
    };
}
