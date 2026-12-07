using UnityEngine;
using UnityEngine.SceneManagement;

/// Chapter 1's gatekeeper eagle. It hovers on the trail just before the house and dives at Foxy to shove them
/// back (no blood, no hurt stun) until all four puzzle pieces are collected.
///
/// The component attaches itself to the level's existing Eagle prefab, so only the scene's house position and a
/// few tuned distances live here. `EagleGate.GetOrCreate` is also called by StoryChapterFinish when no eagle was
/// placed by hand in the scene.
public sealed class EagleGate : MonoBehaviour
{
    [Tooltip("Distance from the house (Finish) where the eagle's patrol line sits.")]
    public float guardDistance = 5f;
    [Tooltip("How far above its hover line the eagle chases a jumping Foxy.")]
    public float jumpReach = 5f;

    static bool bootstrapped;

    EagleEnemy eagle;
    FoxyController foxy;
    StoryChapterFinish finish;
    float guardX;
    bool warned;
    bool opening;
    BoxCollider2D fence;

    public EagleEnemy Eagle => eagle;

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
        if (fence != null) return;   // Bootstrap and StoryChapterFinish.Start both call this
        finish = chapterFinish;
        foxy = FindAnyObjectByType<FoxyController>();
        if (finish == null || foxy == null)
        {
            enabled = false;
            return;
        }

        guardX = finish.transform.position.x - Mathf.Max(0f, guardDistance);
        eagle = GetComponent<EagleEnemy>();
        if (eagle != null && GameSession.PuzzlePieces >= GameSession.PiecesPerLevel)
        {
            // Already unlocked (e.g. a scene reload while the gate was open): no guard, no extra speech.
            eagle.FlyAway(LevelRightEdge() + 40f);
            enabled = false;
            return;
        }
        if (eagle != null)
        {
            eagle.transform.position = new Vector3(guardX, foxy.transform.position.y + 3.4f, 0f);
            eagle.MoveHome(eagle.transform.position);
            eagle.patrolRange = 0.6f;
            eagle.speed = 0.8f;
            eagle.bobHeight = 0.22f;
            eagle.diveAtPlayer = true;
            eagle.shoveOnly = true;
            eagle.guardLine = true;
            eagle.spotRange = 6f;
            eagle.diveDepth = 3f;
            eagle.diveHeight = jumpReach;
            var guardCollider = GetComponent<Collider2D>();
            var foxyCollider = foxy.GetComponent<Collider2D>();
            if (guardCollider != null && foxyCollider != null)
            {
                // Let Foxy walk through the guard's picture: the shove, not a solid wall, keeps them out.
                Physics2D.IgnoreCollision(guardCollider, foxyCollider, true);
            }

            // A soft back-stop behind the guard: jumping over the eagle still cannot reach the house.
            var fenceGo = new GameObject("Gate Back-Stop");
            fenceGo.transform.position = new Vector3(guardX + 0.8f, eagle.transform.position.y + 2f, 0f);
            fence = fenceGo.AddComponent<BoxCollider2D>();
            fence.size = new Vector2(0.3f, 9f);
            fence.isTrigger = true;
            fenceGo.AddComponent<EagleGateFence>().Init(this);
        }
    }

    /// Called when Foxy touches the back-stop: push them out, but only while the gate is shut.
    internal void ShoveBack(FoxyController other)
    {
        if (eagle == null || eagle.GateOpen) return;
        other.Shove(-1f, 10f, 4.5f);
    }

    internal void RemoveFence()
    {
        if (fence != null) Destroy(fence.gameObject);
    }

    void Update()
    {
        if (eagle == null || foxy == null || finish == null)
            return;

        if (!eagle.GateOpen && GameSession.PuzzlePieces >= GameSession.PiecesPerLevel)
        {
            // The fourth piece opens the gate: Helper says "good job", then the eagle flies off to the right.
            OpenForGood();
            return;
        }

        if (eagle.GateOpen)
        {
            enabled = false;
            return;
        }

        // Close enough that the eagle has started to swoop, or Foxy shoved against it.
        if (foxy.transform.position.x <= guardX - 3f)
            return;

        if (warned || HelperDialog.IsOpen || Time.timeScale <= 0f)
            return;

        warned = true;
        HelperDialog.Show(string.Format(HelperScript.Chapter1GateWarning,
            GameSession.PuzzlePieces, GameSession.PiecesPerLevel));
    }

    void OpenForGood()
    {
        if (opening) return;
        // Wait for the fourth piece's own Helper line to close rather than dropping this speech.
        if (HelperDialog.IsOpen || Time.timeScale <= 0f || ControlsGuide.AnyOpen)
            return;
        opening = true;
        HelperDialog.Show(HelperScript.Chapter1GateOpen, () =>
        {
            if (eagle != null) eagle.FlyAway(LevelRightEdge() + 40f);
        });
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
