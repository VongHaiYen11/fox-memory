using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// A checkpoint flag standing on the ground. Once Foxy gets past it, the pennant turns red with a few sparkles
/// and a pit fall brings Foxy back here (FoxyController.SetCheckpoint), at the cost of half the blood bar.
/// Story chapters get theirs from StoryCheckpoints, Endless Mode from EndlessCheckpoints.
public sealed class Checkpoint : MonoBehaviour
{
    static readonly Color Red = new Color32(255, 140, 128, 255);

    /// Raised when Foxy reaches any checkpoint.
    public static event Action<Checkpoint> Reached;

    public bool IsReached { get; private set; }
    /// The foot of the flag, on the ground: where Foxy comes back.
    public Vector2 Feet => transform.position;

    FoxyController player;
    SpriteRenderer flag;

    /// Plants a checkpoint with its foot at `feet`.
    public static Checkpoint Create(Vector2 feet, Transform parent = null)
    {
        var go = new GameObject("Checkpoint");
        if (parent) go.transform.SetParent(parent, false);
        go.transform.position = feet;
        return go.AddComponent<Checkpoint>();
    }

    /// The ground under (x, fromY) going down at most `depth`, ignoring Foxy, enemies, spikes and triggers;
    /// tries a little to either side when x is over a gap. False when there's no ground nearby.
    public static bool FindGround(float x, float fromY, float depth, float searchRight, float searchLeft, out Vector2 feet)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(Physics2D.DefaultRaycastLayers);
        var hits = new List<RaycastHit2D>();
        for (float d = 0f; d <= Mathf.Max(searchRight, searchLeft); d += 0.5f)
        {
            foreach (float dx in new[] { d, -d })
            {
                if (dx > searchRight || -dx > searchLeft || (d > 0f && dx == 0f)) continue;
                hits.Clear();
                Physics2D.Raycast(new Vector2(x + dx, fromY), Vector2.down, filter, hits, depth);
                foreach (var hit in hits)
                {
                    if (hit.normal.y < 0.5f) continue;
                    if (hit.rigidbody && hit.rigidbody.GetComponent<FoxyController>()) continue;
                    if (hit.collider.GetComponentInParent<EnemyBase>() || hit.collider.GetComponentInParent<Hazard>()) break;
                    feet = new Vector2(x + dx, hit.point.y);
                    return true;
                }
            }
        }
        feet = new Vector2(x, fromY);
        return false;
    }

    void Awake()
    {
        flag = gameObject.AddComponent<SpriteRenderer>();
        flag.sprite = PixelSprites.CheckpointFlag(0, false);
        flag.sortingOrder = 18;   // behind Foxy (20), in front of the tiles
    }

    void Update()
    {
        flag.sprite = PixelSprites.CheckpointFlag((int)(Time.time * 6f) % 3, IsReached);
        if (IsReached || Time.timeScale <= 0f) return;
        if (!player) player = FindAnyObjectByType<FoxyController>();
        if (player && !player.IsDead && !player.IsFrozen && player.BodyPosition.x >= transform.position.x - 0.25f)
            Reach();
    }

    void Reach()
    {
        IsReached = true;
        if (!player.SetCheckpoint(Feet + new Vector2(0f, 0.05f))) return;
        Vector2 at = (Vector2)transform.position + new Vector2(0.5f, 1.5f);
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.PI * 2f;
            PixelParticles.Instance.Emit(new PixelParticles.Spec
            {
                sprite = i % 3 == 0 ? PixelSprites.Sparkle : PixelSprites.SmallSparkle, color = Red,
                life = 0.7f, gravity = 2f, drag = 1.5f, order = 22,
            }, at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(2f, 3.5f));
        }
        GameAudio.Play(Sfx.PowerUp);
        Reached?.Invoke(this);
    }
}

/// The story chapters' checkpoints: flat, safe ground roughly evenly along each level, away from holes and
/// spikes (picked from the level layouts). Each entry is (x, ground height); the exact ground is found at load.
/// A scene that already holds Checkpoint objects keeps those instead (drag them where you like).
public static class StoryCheckpoints
{
    static readonly Dictionary<string, Vector2[]> Places = new Dictionary<string, Vector2[]>
    {
        { "Level1", new[] { new Vector2(81f, 2f), new Vector2(137f, 6f), new Vector2(205f, 7f) } },
        { "Level2", new[] { new Vector2(100f, 2f), new Vector2(174f, 1f), new Vector2(243f, 2f) } },
        { "Level3", new[] { new Vector2(88f, 3f), new Vector2(140f, 3f), new Vector2(200f, 3f), new Vector2(271f, 3f), new Vector2(322f, 3f) } },
    };

    static bool bootstrapped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (bootstrapped) return;
        bootstrapped = true;
        SceneManager.sceneLoaded += (scene, mode) => Place(scene);
        Place(SceneManager.GetActiveScene());
    }

    static void Place(Scene scene)
    {
        if (!Places.TryGetValue(scene.name, out var places)) return;
        if (UnityEngine.Object.FindAnyObjectByType<StoryChapterFinish>() == null) return;
        if (UnityEngine.Object.FindAnyObjectByType<Checkpoint>() != null) return;

        var root = new GameObject("Checkpoints");
        SceneManager.MoveGameObjectToScene(root, scene);
        foreach (var p in places)
        {
            // Fallback: the ground height from the layout.
            if (!Checkpoint.FindGround(p.x, p.y + 1.2f, 3f, 3f, 3f, out var feet)) feet = p;
            Checkpoint.Create(feet, root.transform);
        }
    }
}
