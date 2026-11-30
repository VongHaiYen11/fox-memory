using System;

/// Score and health for the current run of the level. Reset whenever the level (re)loads.
public static class GameSession
{
    public static int Cherries { get; private set; }
    public static int Gems { get; private set; }
    public static int Memories { get; private set; }
    public static int Hearts { get; private set; }
    public static int MaxHearts { get; private set; }

    public static event Action Changed;

    public static void Reset(int maxHearts)
    {
        MaxHearts = maxHearts;
        Hearts = maxHearts;
        Cherries = 0;
        Gems = 0;
        Memories = 0;
        ShopInventory.Clear();
        Changed?.Invoke();
    }

    public static void Collect(CollectibleType type)
    {
        if (type == CollectibleType.Cherry) Cherries++;
        else if (type == CollectibleType.Gem) Gems++;
        else Memories++;
        Changed?.Invoke();
    }

    public static void SetHearts(int hearts)
    {
        Hearts = Math.Max(0, hearts);
        Changed?.Invoke();
    }

    public static bool TrySpendGems(int amount)
    {
        if (amount <= 0 || Gems < amount)
            return false;

        Gems -= amount;
        Changed?.Invoke();
        return true;
    }
}
