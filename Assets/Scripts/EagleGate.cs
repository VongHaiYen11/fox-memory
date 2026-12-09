using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(EagleEnemy))]
public sealed class EagleGate : MonoBehaviour
{
    const float GuardDistance = 8f;
    const float PatrolDistance = 4.8f;
    const float HouseClearance = 3.5f;

    static bool bootstrapped;

    EagleEnemy eagle;
    FoxyController foxy;
    float cherryX;
    bool warned;
    bool opening;
    bool bound;

    internal bool HasEnoughPieces => GameSession.PuzzlePieces >= GameSession.PiecesPerLevel;

    /// Runs on every story scene; only chapter 1 (Level 1) gets a guard, so this does not depend on the
    /// order of StoryChapterFinish.Start.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!bootstrapped)
        {
            bootstrapped = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name.StartsWith("SkillTest_")) return;   // copies of Level 1: no story gate here
        var finish = FindAnyObjectByType<StoryChapterFinish>();
        if (finish == null || finish.Chapter != 1) return;
        if (FindAnyObjectByType<EagleGate>() != null) return;
        GetOrCreate(finish);
    }

    public static EagleGate GetOrCreate(StoryChapterFinish chapterFinish)
    {
        if (chapterFinish.gameObject.scene.name.StartsWith("SkillTest_")) return null;
        var existing = FindAnyObjectByType<EagleGate>();
        if (existing != null)
        {
            existing.Bind(chapterFinish);
            return existing;
        }

        // A copy of the level's own eagle, so the decorative eagles already on the trail stay where they are.
        var source = FindTemplate();
        if (source == null)
        {
            Debug.LogWarning("[EagleGate] Chapter 1 has no Eagle prefab in the scene to use as the gatekeeper.");
            return null;
        }
        var copy = Instantiate(source.gameObject);
        copy.name = "Gate Eagle";
        var gate = copy.AddComponent<EagleGate>();
        gate.Bind(chapterFinish);
        return gate;
    }

    static EagleEnemy FindTemplate()
    {
        foreach (var candidate in FindObjectsByType<EagleEnemy>(FindObjectsSortMode.None))
            if (candidate.GetComponent<EagleGate>() == null) return candidate;
        return null;
    }

    void Bind(StoryChapterFinish chapterFinish)
    {
        if (bound) return;   // Bootstrap and StoryChapterFinish.Start both call this
        bound = true;
        foxy = FindAnyObjectByType<FoxyController>();
        if (foxy == null)
        {
            enabled = false;
            return;
        }

        Vector3 house = chapterFinish.transform.position;
        float guardX = house.x - GuardDistance;
        cherryX = LastCherryX(house.x, guardX - 3f);
        eagle = GetComponent<EagleEnemy>();
        eagle.MoveHome(new Vector3(house.x - PatrolDistance, house.y + 3.4f, house.z));
        eagle.patrolRange = 0.6f;
        eagle.speed = 0.8f;
        eagle.bobHeight = 0.22f;
        eagle.Guard(this, foxy, guardX, house.x - HouseClearance);
    }

    static float LastCherryX(float houseX, float fallback)
    {
        float lastX = float.NegativeInfinity;
        foreach (var pickup in FindObjectsByType<Collectible>(FindObjectsSortMode.None))
        {
            float x = pickup.transform.position.x;
            if (pickup.type == CollectibleType.Cherry && x < houseX)
                lastX = Mathf.Max(lastX, x);
        }
        return float.IsNegativeInfinity(lastX) ? fallback : lastX;
    }

    internal bool TryShove(FoxyController other)
    {
        return !HasEnoughPieces && !eagle.GateOpen && other == foxy && foxy.ShoveFromEagle(cherryX);
    }

    void Update()
    {
        if (eagle == null || foxy == null || foxy.IsDead || foxy.IsFrozen || opening ||
            foxy.BodyPosition.x < cherryX || HelperDialog.IsOpen || Time.timeScale <= 0f || ControlsGuide.AnyOpen)
            return;

        if (HasEnoughPieces)
        {
            opening = true;
            HelperDialog.Show(HelperScript.Chapter1GateOpen, () =>
            {
                if (eagle != null) eagle.FlyAway(LevelRightEdge() + 4f);
            });
            return;
        }

        if (warned) return;
        warned = true;
        HelperDialog.Show(string.Format(HelperScript.Chapter1GateWarning,
            GameSession.PuzzlePieces, GameSession.PiecesPerLevel));
    }

    static float LevelRightEdge()
    {
        float right = 0f;
        foreach (var tm in FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsSortMode.None))
        {
            if (tm.GetUsedTilesCount() == 0) continue;
            tm.CompressBounds();
            right = Mathf.Max(right, tm.localBounds.max.x + tm.transform.position.x);
        }
        return right;
    }
}
