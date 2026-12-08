using System.Collections.Generic;
using UnityEngine;

/// Endless Mode's checkpoints (ChunkSpawner adds it): a flag at every speed-up, i.e. every Milestone Every metres
/// of EndlessRun, planted on the ground just as it comes into view. Reaching one keeps the chunks from it on
/// placed (ChunkSpawner.KeepFromX), so a pit fall can bring Foxy back to it; the older flags are taken away.
[DefaultExecutionOrder(210)]   // after the camera has moved this frame
public class EndlessCheckpoints : MonoBehaviour
{
    [Tooltip("Metres between checkpoints (taken from EndlessRun's Milestone Every when there is one).")]
    public int every = 100;

    ChunkSpawner spawner;
    Camera cam;
    int next = 1;
    readonly List<Checkpoint> planted = new List<Checkpoint>();

    void Start()
    {
        spawner = GetComponent<ChunkSpawner>();
        if (!spawner) spawner = FindAnyObjectByType<ChunkSpawner>();
        var run = FindAnyObjectByType<EndlessRun>();
        if (run && run.milestoneEvery > 0) every = run.milestoneEvery;
        cam = spawner && spawner.viewCamera ? spawner.viewCamera : Camera.main;
        Checkpoint.Reached += OnReached;
    }

    void OnDestroy() => Checkpoint.Reached -= OnReached;

    void LateUpdate()
    {
        if (!spawner || !cam || every <= 0) return;
        float x = spawner.DistanceOriginX + next * every;
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        Vector2 c = cam.transform.position;
        if (c.x + halfW + 4f < x) return;

        next++;
        // On the ground at the mark, or a little further on if the mark is over a pit.
        if (Checkpoint.FindGround(x, c.y + halfH + 6f, halfH * 2f + 20f, 10f, 0f, out var feet))
            planted.Add(Checkpoint.Create(feet, transform));
    }

    void OnReached(Checkpoint reached)
    {
        if (!planted.Contains(reached)) return;
        if (spawner) spawner.KeepFromX = reached.Feet.x - 1f;
        // The flags behind this one are no use any more (their ground goes with the old chunks).
        for (int i = planted.Count - 1; i >= 0; i--)
        {
            if (planted[i] == reached || !planted[i] || planted[i].Feet.x > reached.Feet.x) continue;
            Destroy(planted[i].gameObject);
            planted.RemoveAt(i);
        }
    }
}
