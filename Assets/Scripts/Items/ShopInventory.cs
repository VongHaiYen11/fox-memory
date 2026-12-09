using System;
using UnityEngine;

/// The four items sold in the shop, in display order.
public enum ShopItem
{
    RedPotion = 0,
    GreenPotion = 1,
    Shield = 2,
    Sword = 3,
}

/// Per-run stock of the shop items. Buying spends gems; using spends one item.
/// Cleared with the rest of the run in GameSession.Reset.
public static class ShopInventory
{
    public const int ItemCount = 4;

    static readonly int[] counts = new int[ItemCount];

    /// Raised whenever a count or price changes (shop panel + hotbar refresh).
    public static event Action Changed;

    public static int Count(ShopItem item)
    {
        int index = (int)item;
        return index >= 0 && index < ItemCount ? counts[index] : 0;
    }

    public static int Price(ShopItem item) => item switch
    {
        ShopItem.RedPotion => 5,
        ShopItem.GreenPotion => 5,
        ShopItem.Shield => 8,
        ShopItem.Sword => 11,
        _ => 0,
    };

    public static bool CanAfford(ShopItem item) => GameSession.Gems >= Price(item);

    /// Buys one item with gems. Returns false when there are not enough gems.
    public static bool TryBuy(ShopItem item)
    {
        int price = Price(item);
        if (price <= 0 || !GameSession.TrySpendGems(price))
            return false;

        int index = (int)item;
        counts[index]++;
        Changed?.Invoke();
        return true;
    }

    /// Spends one item from the hotbar. Returns false when the stack is empty.
    public static bool TryUse(ShopItem item)
    {
        int index = (int)item;
        if (index < 0 || index >= ItemCount || counts[index] <= 0)
            return false;

        counts[index]--;
        Changed?.Invoke();
        return true;
    }

    public static void Clear()
    {
        for (int i = 0; i < ItemCount; i++)
            counts[i] = 0;

        Changed?.Invoke();
    }
}
