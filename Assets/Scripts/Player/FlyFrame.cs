using UnityEngine;

/// The pictures used while flying (Foxy with the red potion, and Shade off the ground): Foxy's jump frames,
/// f-01 going up (or level) and f-02 going down. Copied to Resources/Characters so every scene can load them.
public static class FlyFrame
{
    static Sprite up, down;
    static bool loaded;

    public static Sprite Up { get { Load(); return up; } }
    public static Sprite Down { get { Load(); return down; } }

    /// f-02 while moving down, otherwise f-01.
    public static Sprite For(bool movingDown) => movingDown && Down != null ? Down : Up;

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        up = Resources.Load<Sprite>("Characters/foxy_fly");
        down = Resources.Load<Sprite>("Characters/foxy_fly_down");
        if (up == null || down == null) Debug.LogWarning("[FlyFrame] Resources/Characters/foxy_fly(_down) is missing.");
    }
}
