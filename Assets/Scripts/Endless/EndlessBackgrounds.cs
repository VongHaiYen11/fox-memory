using System.Collections.Generic;
using UnityEngine;

/// Endless Mode backgrounds that change with the ground, seamlessly. Each zone visit owns a stretch of the world:
/// from the middle of the pit where it starts to the middle of the pit where the next visit starts. The two zones'
/// backgrounds blend over blendWidth around that line (0 = cut straight), so the next zone's sky scrolls into view
/// from the right together with its ground: there is no moment where the background "switches".
[DefaultExecutionOrder(200)]   // after the player, CameraFollow2D and ChunkSpawner have moved this frame
public class EndlessBackgrounds : MonoBehaviour
{
    public ChunkSpawner spawner;
    public Camera viewCamera;
    [Tooltip("One background per zone (Assets/Endless/Backgrounds).")]
    public List<ZoneBackground> backgrounds = new List<ZoneBackground>();
    [Tooltip("How wide (world units) the soft change from one zone's background to the next is, centred on the pit " +
             "between them. 0 = they meet side by side, cut straight at the middle of the pit.")]
    [Min(0f)] public float blendWidth = 8f;
    [Tooltip("Sorting order added to the background further right where two zones meet.")]
    public int topBoost = 20;
    [Tooltip("The backgrounds don't move up and down, so the camera's top limit follows the top of the zone picture " +
             "on screen (the lower one while two zones meet): the view never shows above a picture.")]
    public bool limitCameraTop = true;

    CameraFollow2D follow;
    float cameraTopCap;

    readonly Dictionary<EndlessZone, ZoneBackground> byZone = new Dictionary<EndlessZone, ZoneBackground>();
    readonly List<(ZoneBackground bg, float from, float to)> visible = new List<(ZoneBackground, float, float)>();

    void Start()
    {
        if (!viewCamera) viewCamera = Camera.main;
        if (!spawner) spawner = FindAnyObjectByType<ChunkSpawner>();
        follow = viewCamera ? viewCamera.GetComponent<CameraFollow2D>() : null;
        if (follow) cameraTopCap = follow.maxTop;
        foreach (var prefab in backgrounds)
        {
            if (!prefab || byZone.ContainsKey(prefab.zone)) continue;
            var bg = Instantiate(prefab, transform);
            bg.name = prefab.name;
            bg.gameObject.SetActive(false);
            byZone[prefab.zone] = bg;
        }
        LateUpdate();
    }

    void LateUpdate()
    {
        if (!spawner || !viewCamera || byZone.Count == 0) return;
        var visits = spawner.ZoneVisits;
        if (visits.Count == 0) return;

        float halfW = viewCamera.orthographicSize * viewCamera.aspect;
        float camL = viewCamera.transform.position.x - halfW, camR = viewCamera.transform.position.x + halfW;
        float half = blendWidth * 0.5f, seamMid = spawner.rules.zoneSeamGap * 0.5f;

        // Visits whose stretch (plus the blend) overlaps the view: at most two, as a visit is wider than the view.
        visible.Clear();
        for (int i = 0; i < visits.Count; i++)
        {
            float from = float.IsNegativeInfinity(visits[i].seamStartX) ? float.NegativeInfinity : visits[i].seamStartX + seamMid - half;
            float to = i + 1 < visits.Count ? visits[i + 1].seamStartX + seamMid + half : float.PositiveInfinity;
            if (to < camL || from > camR) continue;
            if (!byZone.TryGetValue(visits[i].zone.zone, out var bg)) continue;
            visible.RemoveAll(v => v.bg == bg);   // the same zone again (never on screen twice): keep the nearest visit
            visible.Add((bg, from, to));
        }

        foreach (var bg in byZone.Values)
        {
            int index = visible.FindIndex(v => v.bg == bg);
            if (index < 0) { if (bg.gameObject.activeSelf) bg.gameObject.SetActive(false); continue; }
            if (!bg.gameObject.activeSelf) bg.gameObject.SetActive(true);
            var v = visible[index];
            bg.SetRange(v.from, blendWidth, v.to);
            bg.SetOrderBoost(index == visible.Count - 1 && visible.Count > 1 ? topBoost : 0);
            bg.Layout(viewCamera);
        }

        if (limitCameraTop && follow && visible.Count > 0)
        {
            float top = cameraTopCap;
            foreach (var v in visible) top = Mathf.Min(top, v.bg.top);
            follow.maxTop = top;   // CameraFollow2D eases the camera down if it was higher
        }
    }
}
