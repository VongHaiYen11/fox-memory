using System;
using UnityEngine;

/// Blood (health), cherry power, collectibles and the gem wallet for the current run.
///
/// Blood: enemies and spikes each take a different amount; at 0 Foxy dies.
/// Power: every cherry fills the power bar; Foxy spends it to run faster and jump higher (hold Sprint / Shift).
///
/// Gems are the game's currency and persist between levels (PlayerPrefs):
///   - gems picked up during a level are *pending* until that chapter is finished;
///   - finishing a chapter banks them into the shared wallet;
///   - dying (and giving up) or restarting throws the pending gems of that attempt away;
///   - an Endless run banks its gems when it ends (game over, restart or quit).
public static class GameSession
{
    const string WalletKey = "FoxMemory.Wallet.Gems";
    static int collectedKinds;

    public static int PendingGems { get; private set; }
    public static int Memories { get; private set; }
    public static int PuzzlePieces { get; private set; }
    /// Every story chapter hides this many puzzle pieces; all of them unlock its challenge.
    public const int PiecesPerLevel = 4;
    public static int Blood { get; private set; }
    public static int MaxBlood { get; private set; }

    public const float MaxPower = 100f;
    public const float PowerPerCherry = 10f;
    /// Changes every frame while boosting, so it does not raise Changed; the HUD reads it each frame.
    public static float Power { get; private set; }

    /// Gems already banked from finished levels (saved between sessions).
    public static int BankedGems => Mathf.Max(0, PlayerPrefs.GetInt(WalletKey, 0));

    /// Total spendable gems: the banked wallet plus what was picked up in this attempt.
    public static int Gems => BankedGems + PendingGems;

    public static event Action Changed;

    public static bool HasCollected(CollectibleKind kind) => (collectedKinds & (1 << (int)kind)) != 0;

    public static void Reset(int maxBlood)
    {
        MaxBlood = Mathf.Max(1, maxBlood);
        Blood = MaxBlood;
        Power = 0f;
        PendingGems = 0;   // a new attempt starts with nothing pending; the wallet is kept
        Memories = 0;
        PuzzlePieces = 0;
        collectedKinds = 0;
        ShopInventory.Clear();
        Changed?.Invoke();
    }

    public static void Collect(CollectibleType type, CollectibleKind kind = CollectibleKind.Secret)
    {
        if (type == CollectibleType.Cherry) Power = Mathf.Min(MaxPower, Power + PowerPerCherry);
        else if (type == CollectibleType.Gem) PendingGems++;
        else
        {
            Memories++;
            if (kind == CollectibleKind.Puzzle) PuzzlePieces++;
            collectedKinds |= 1 << (int)kind;
        }
        Changed?.Invoke();
    }

    /// Adds this attempt's gems into the shared wallet. Called when a chapter is finished.
    public static void BankLevelGems()
    {
        if (PendingGems <= 0)
            return;

        PlayerPrefs.SetInt(WalletKey, BankedGems + PendingGems);
        PlayerPrefs.Save();
        PendingGems = 0;
        Changed?.Invoke();
    }

    /// Throws away the gems collected in this attempt (death / give up / restart).
    public static void DiscardPendingGems()
    {
        if (PendingGems == 0)
            return;

        PendingGems = 0;
        Changed?.Invoke();
    }

    /// Clears the saved wallet (used for testing and for a "new game" option).
    public static void ResetWallet()
    {
        PlayerPrefs.DeleteKey(WalletKey);
        PlayerPrefs.Save();
        PendingGems = 0;
        Changed?.Invoke();
    }

    public static void SetBlood(int blood)
    {
        Blood = Mathf.Clamp(blood, 0, MaxBlood);
        Changed?.Invoke();
    }

    /// Uses up to `amount` power (the boost drains it over time). Returns false when there is none left.
    public static bool DrainPower(float amount)
    {
        if (Power <= 0f)
            return false;
        Power = Mathf.Max(0f, Power - amount);
        return true;
    }

    /// Spends exactly `amount` power (a boosted jump), or nothing if there is not enough.
    public static bool TrySpendPower(float amount)
    {
        if (Power < amount)
            return false;
        Power -= amount;
        return true;
    }

    /// Spends from this attempt's gems first, then from the saved wallet.
    public static bool TrySpendGems(int amount)
    {
        if (amount <= 0 || Gems < amount)
            return false;

        int fromPending = Mathf.Min(PendingGems, amount);
        PendingGems -= fromPending;

        int fromWallet = amount - fromPending;
        if (fromWallet > 0)
        {
            PlayerPrefs.SetInt(WalletKey, Mathf.Max(0, BankedGems - fromWallet));
            PlayerPrefs.Save();
        }

        Changed?.Invoke();
        return true;
    }
}
