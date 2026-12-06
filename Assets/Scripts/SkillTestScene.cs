#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// Testing aid for the shop skills (editor and development builds only). The scenes in Assets/Scenes/SkillTests
/// (SkillTest_Fly, _Flip, _Shield, _Sword: copies of Level 1; SkillTest_Carrier: a copy of Level 2 with its
/// item-carrying enemies kept and moved just ahead of Foxy) are opened and played straight from the editor:
///   - the level is rebuilt as the straight test course (TestCourse), with no Helper intro;
///   - Foxy starts with TestGems gems (this attempt's, not saved), so the shop can be tried as in the real game:
///     buy (cart button), "Purchase successful!" -> Use now / Later, then 1-4 or a hotbar click -> Use (Y) / Cancel (X);
///   - for a quick look at an animation without buying: K uses the scene's skill, Shift+1-4 picks another skill
///     and uses it (nothing is spent);
///   - Shield and Sword scenes get a row of enemies to bump into.
public sealed class SkillTestScene : MonoBehaviour
{
    const string Prefix = "SkillTest_";
    const int EnemyCount = 6;
    const int TestGems = 60;   // enough for a few of every item

    static readonly string[] Names = { "Fly", "Flip", "Shield", "Sword" };

    /// True in a SkillTest_ scene.
    public static bool Active => SceneManager.GetActiveScene().name.StartsWith(Prefix);

    /// SkillTest_Carrier (a copy of Level 2): the enemies that carry an item stay, moved just ahead of Foxy.
    public static bool KeepCarriers => SceneManager.GetActiveScene().name == Prefix + "Carrier";

    /// The reminder shown at the top of the screen (by SkillTestLabel).
    public static string Status { get; private set; } = "";

    static bool bootstrapped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (bootstrapped) return;
        bootstrapped = true;
        SceneManager.sceneLoaded += (scene, mode) => CreateForScene();
        CreateForScene();
    }

    static void CreateForScene()
    {
        if (!Active || FindAnyObjectByType<SkillTestScene>() != null) return;
        string skill = SceneManager.GetActiveScene().name.Substring(Prefix.Length);
        int index = System.Array.FindIndex(Names, n => n.Equals(skill, System.StringComparison.OrdinalIgnoreCase));
        var test = new GameObject("Skill Test").AddComponent<SkillTestScene>();
        test.item = (ShopItem)Mathf.Max(0, index);
    }

    ShopItem item;
    FoxyController foxy;
    bool ready;

    IEnumerator Start()
    {
        foxy = FindAnyObjectByType<FoxyController>();
        UpdateStatus();
        if (KeepCarriers)
            BringCarriers();
        else if (item == ShopItem.Shield || item == ShopItem.Sword)
            SpawnEnemies();

        // Let the controls guide (if it opens) be closed first.
        yield return null;
        yield return null;
        while (Time.timeScale <= 0f || ControlsGuide.AnyOpen || HelperDialog.IsOpen)
            yield return null;
        for (int i = 0; i < TestGems; i++)
            GameSession.Collect(CollectibleType.Gem);
        ready = true;
    }

    void Update()
    {
        if (!ready || foxy == null || Time.timeScale <= 0f) return;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.kKey.wasPressedThisFrame) Use();
            // Shift+1-4: plain 1-4 are the real hotbar keys (they use a bought item, as in the real game).
            for (int i = 0; i < Names.Length; i++)
                if (kb.shiftKey.isPressed && (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame))
                {
                    item = (ShopItem)i;
                    UpdateStatus();
                    Use();
                }
        }

    }

    void Use()
    {
        if (foxy == null || foxy.IsDead) return;
        foxy.ActivatePowerUp(item);
    }


    void UpdateStatus() =>
        Status = $"Skill test: {Names[(int)item]}  -  Shop to buy, 1-4 to use  -  K / Shift+1-4: free test";

    /// The level's item carriers (gold outline, twinkles, the real item) a few steps apart ahead of Foxy; flying
    /// ones keep a little height. Defeat one (stomp it, or the sword) to see its item drop.
    void BringCarriers()
    {
        if (foxy == null) return;
        AddMissingCarriers();
        var start = foxy.transform.position;
        int i = 0;
        var placed = new System.Collections.Generic.HashSet<System.Type>();
        foreach (var carrier in FindObjectsByType<ItemCarrier>(FindObjectsSortMode.None))
        {
            var enemy = carrier.GetComponent<EnemyBase>();
            if (enemy == null) continue;
            if (!placed.Add(enemy.GetType())) { enemy.gameObject.SetActive(false); continue; }   // one of each kind
            float height = enemy is EagleEnemy ? 3f : 0.5f;
            enemy.MoveHome(new Vector3(start.x + 10f + i * 9f, start.y + height, 0f));
            i++;
        }
        if (i == 0) Debug.LogWarning("[SkillTest] This level has no enemy carrying an item.");
    }

    /// One carrier of each kind (frog, eagle, opossum): a kind the level has no carrier for gets a copy of one of
    /// its plain enemies of that kind made into a carrier, with the same outline and twinkles as the others,
    /// carrying a gem. (A copy, because the test course clears the level's own plain enemies.)
    void AddMissingCarriers()
    {
        ItemCarrier look = FindAnyObjectByType<ItemCarrier>();
        if (look == null)
        {
            Debug.LogWarning("[SkillTest] No carrier in this level to copy the look from.");
            return;
        }
        var kinds = new System.Func<EnemyBase, bool>[]
        {
            e => e is FrogEnemy,
            e => e is EagleEnemy,
            e => e is WalkerEnemy,   // opossum
        };
        var carriers = FindObjectsByType<ItemCarrier>(FindObjectsSortMode.None);
        var enemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
        foreach (var kind in kinds)
        {
            bool has = false;
            foreach (var c in carriers)
                if (c.GetComponent<EnemyBase>() is EnemyBase e && kind(e)) { has = true; break; }
            if (has) continue;
            EnemyBase plain = null;
            foreach (var e in enemies)
                if (kind(e) && e.GetComponent<ItemCarrier>() == null) { plain = e; break; }
            if (plain == null)
            {
                Debug.LogWarning("[SkillTest] This level has no enemy of one of the kinds to make a carrier.");
                continue;
            }
            MakeCarrier(plain, look);
        }
    }

    void MakeCarrier(EnemyBase plain, ItemCarrier look)
    {
        Collectible gem = null;
        foreach (var c in FindObjectsByType<Collectible>(FindObjectsSortMode.None))
            if (c.type == CollectibleType.Gem) { gem = c; break; }

        // Made inactive, so the carrier's settings are in place before its Awake builds the outline.
        bool wasActive = plain.gameObject.activeSelf;
        plain.gameObject.SetActive(false);
        var copy = Instantiate(plain.gameObject, plain.transform.position, Quaternion.identity);
        plain.gameObject.SetActive(wasActive);
        copy.name = "Skill Test Enemy (" + plain.GetType().Name + " carrier)";   // the test course keeps these
        var carrier = copy.AddComponent<ItemCarrier>();
        // Its own gem, kept under a hidden holder (picking up the level's gems must not take it away).
        // Copies made from it by the drop have no parent, so they appear as normal.
        if (gem != null)
        {
            var holder = new GameObject("Carrier Test Item");
            holder.SetActive(false);
            carrier.itemPrefab = Instantiate(gem.gameObject, holder.transform);
        }
        carrier.outlineColor = look.outlineColor;
        carrier.outlineAlpha = look.outlineAlpha;
        carrier.outerGlow = look.outerGlow;
        carrier.pulsePeriod = look.pulsePeriod;
        carrier.sparkleFrames = look.sparkleFrames;
        carrier.sparkleFps = look.sparkleFps;
        carrier.sparkleCount = look.sparkleCount;
        carrier.sparkleDelay = look.sparkleDelay;
        carrier.pixelsPerUnit = look.pixelsPerUnit;
        copy.SetActive(true);
    }

    /// A row of copies of one of the level's enemies ahead of Foxy (one that doesn't carry an item). Made before
    /// the test course clears the level's own enemies at the end of this frame.
    void SpawnEnemies()
    {
        if (foxy == null) return;
        EnemyBase template = null;
        foreach (var enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (enemy.GetComponent<ItemCarrier>() == null)
            {
                template = enemy;
                break;
            }
        if (template == null)
        {
            Debug.LogWarning("[SkillTest] No enemy in this level to copy.");
            return;
        }

        var start = foxy.transform.position;
        for (int i = 0; i < EnemyCount; i++)
        {
            var copy = Instantiate(template.gameObject, new Vector3(start.x + 10f + i * 7f, start.y + 0.5f, 0f),
                Quaternion.identity);
            copy.name = "Skill Test Enemy " + (i + 1);
        }
    }
}
#endif
