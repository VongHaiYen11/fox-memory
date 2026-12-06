#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

/// Testing aid (editor and development builds only), used by the skill test scenes (SkillTestScene) and nowhere
/// else: the level is rebuilt on load into an easy straight run:
///   - a flat, straight floor from Foxy's start (everything above it in that stretch is cleared, pits filled)
///   - no enemies or hazards, except the test scene's own (its row of test enemies, or the item carriers)
///   - about 100 units long with the house (where the challenge starts) at the end; along the way, spread out:
///     Chapter 1's hint signs and every required item (puzzle pieces and keepsakes, including the ones enemies
///     carry), between groups of gems (25, enough for every paid hint) and cherries.
/// The real level, its tiles and its house are used, so every dialog behaves as in the real chapter.
[DefaultExecutionOrder(-1000)]
public sealed class TestCourse : MonoBehaviour
{
    const int GemCount = 25, CherryCount = 10, GroupSize = 5;
    const float CourseLength = 100f;   // from Foxy's start to the far side of the house

    static bool bootstrapped;
    static int builtScene = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (bootstrapped) return;
        bootstrapped = true;
        PlayerPrefs.DeleteKey("FoxMemory.TestCourse");   // the old Ctrl+T switch for the real chapters, now gone
        var label = new GameObject("Skill Test Label");
        DontDestroyOnLoad(label);
        label.AddComponent<SkillTestLabel>();
        SceneManager.sceneLoaded += (scene, mode) => CreateForScene();
        CreateForScene();
    }

    static void CreateForScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!SkillTestScene.Active || builtScene == scene.handle) return;
        var foxy = FindAnyObjectByType<FoxyController>();
        var finish = FindAnyObjectByType<StoryChapterFinish>();
        if (foxy == null || finish == null) return;
        builtScene = scene.handle;
        // Layout now, before any Start (the hint signs and camera read the level in Start); enemies go in Start,
        // after the 2 Players villain has copied them as templates.
        var course = new GameObject("Test Course").AddComponent<TestCourse>();
        course.Build(foxy, finish);
    }

    Tilemap ground;
    float groundTop;

    void Build(FoxyController foxy, StoryChapterFinish finish)
    {
        float startX = foxy.transform.position.x;
        if (!FindFloor(foxy, out var surfaceCell, out var surfaceTile, out var fillTile))
        {
            Debug.LogWarning("[TestCourse] No ground under Foxy; course not built.");
            return;
        }
        groundTop = ground.CellToWorld(surfaceCell + Vector3Int.up).y;

        // ---- the house at the far end, about CourseLength from Foxy (less if the level is shorter)
        ground.CompressBounds();
        float levelRight = ground.CellToWorld(new Vector3Int(ground.cellBounds.xMax, 0, 0)).x;
        float end = Mathf.Min(startX + CourseLength, levelRight - 2f);
        float houseLeft = MoveHouse(finish, end);

        // ---- everything to collect, spread evenly along the way: single items (signs, puzzle pieces, keepsakes)
        // alternating with little groups of gems and cherries, as in a real level.
        var gems = new List<Collectible>();
        var cherries = new List<Collectible>();
        var singles = new List<System.Action<float>>();
        foreach (var sign in SignsInScene())
        {
            var t = sign;
            singles.Add(x => StandOnGround(t, x));
        }
        foreach (var c in FindObjectsByType<Collectible>(FindObjectsSortMode.None))
        {
            if (c.type == CollectibleType.Gem) gems.Add(c);
            else if (c.type == CollectibleType.Cherry) cherries.Add(c);
            else
            {
                var t = c.transform;
                singles.Add(x => CenterAt(t, new Vector2(x, groundTop + 0.8f)));
            }
        }
        // The items enemies carry, placed on the way instead. Made inside an inactive holder so their drop
        // animation can be removed before it starts (it looks for the ground in Awake, before this floor exists).
        var holder = new GameObject("Test Course Items");
        holder.SetActive(false);
        foreach (var carrier in FindObjectsByType<ItemCarrier>(FindObjectsSortMode.None))
        {
            if (SkillTestScene.KeepCarriers) continue;   // the carrier test scene keeps them on their enemies
            if (carrier.itemPrefab == null) continue;
            var prefab = carrier.itemPrefab;
            singles.Add(x =>
            {
                var item = Instantiate(prefab, new Vector3(x, groundTop + 0.8f, 0f), Quaternion.identity, holder.transform);
                var drop = item.GetComponent<DroppedItem>();
                if (drop) DestroyImmediate(drop);
            });
        }

        var groups = new List<System.Action<float>>();
        int gemIndex = 0, cherryIndex = 0;
        for (int g = 0; g < GemCount / GroupSize; g++)
            groups.Add(x => Group(gems, ref gemIndex, GroupSize, x));
        for (int g = 0; g < CherryCount / GroupSize; g++)
            groups.Add(x => Group(cherries, ref cherryIndex, GroupSize, x));

        var stops = new List<System.Action<float>>();
        for (int i = 0; i < Mathf.Max(singles.Count, groups.Count); i++)
        {
            if (i < groups.Count) stops.Add(groups[i]);
            if (i < singles.Count) stops.Add(singles[i]);
        }
        float from = startX + 4f, to = houseLeft - 5f;
        float step = (to - from) / Mathf.Max(1, stops.Count);
        for (int i = 0; i < stops.Count; i++)
            stops[i](from + step * (i + 0.5f));
        holder.SetActive(true);

        // ---- the floor: flat from just behind Foxy to just past the house
        int fromCol = ground.WorldToCell(new Vector3(startX - 8f, 0f)).x;
        int toCol = ground.WorldToCell(new Vector3(end + 8f, 0f)).x;
        ClearAbove(fromCol, toCol);
        for (int cx = fromCol; cx <= toCol; cx++)
            for (int cy = surfaceCell.y - 3; cy <= surfaceCell.y; cy++)
                ground.SetTile(new Vector3Int(cx, cy, 0), cy == surfaceCell.y ? surfaceTile : fillTile);
        RemoveBlockingProps(foxy, finish, startX - 8f, end + 8f);
        Debug.Log($"[TestCourse] Straight course built ({end - startX:0} units).");
    }

    void Start()
    {
        foreach (var enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (!enemy.name.StartsWith("Skill Test Enemy") &&
                !(SkillTestScene.KeepCarriers && enemy.GetComponent<ItemCarrier>() != null))
                Destroy(enemy.gameObject);
        foreach (var hazard in FindObjectsByType<Hazard>(FindObjectsSortMode.None))
            if (hazard.GetComponent<Tilemap>() == null) Destroy(hazard.gameObject);
        // 2 Players: Shade was placed beside Foxy on the old ground.
        TwoPlayerMatch.Active?.Villain?.PrepareTurn();
    }

    /// The biggest solid tilemap, and the top tile under Foxy's feet.
    bool FindFloor(FoxyController foxy, out Vector3Int surface, out TileBase surfaceTile, out TileBase fillTile)
    {
        surface = default; surfaceTile = fillTile = null;
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            var tc = tm.GetComponent<TilemapCollider2D>();
            if (tc == null || tc.isTrigger) continue;
            if (ground == null || tm.GetUsedTilesCount() > ground.GetUsedTilesCount()) ground = tm;
        }
        if (ground == null) return false;

        var col = foxy.GetComponent<Collider2D>();
        float feet = col ? col.bounds.min.y : foxy.transform.position.y;
        var cell = ground.WorldToCell(new Vector3(foxy.transform.position.x, feet + 0.1f, 0f));
        for (int i = 0; i < 40; i++, cell += Vector3Int.down)
        {
            if (!ground.HasTile(cell)) continue;
            surface = cell;
            surfaceTile = ground.GetTile(cell);
            fillTile = ground.GetTile(cell + Vector3Int.down) ?? surfaceTile;
            return true;
        }
        return false;
    }

    /// Clears every tilemap above the floor in these columns (hazard tilemaps all the way down).
    void ClearAbove(int fromCol, int toCol)
    {
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            tm.CompressBounds();
            var b = tm.cellBounds;
            int from = tm.WorldToCell(new Vector3(ground.CellToWorld(new Vector3Int(fromCol, 0, 0)).x, 0f)).x;
            int to = tm.WorldToCell(new Vector3(ground.CellToWorld(new Vector3Int(toCol, 0, 0)).x, 0f)).x;
            int bottom = tm.GetComponent<Hazard>() != null ? b.yMin : tm.WorldToCell(new Vector3(0f, groundTop + 0.01f)).y;
            for (int cx = from; cx <= to; cx++)
                for (int cy = bottom; cy < b.yMax; cy++)
                    tm.SetTile(new Vector3Int(cx, cy, 0), null);
        }
    }

    /// A little group of gems / cherries centred on x (copies are made if the level has too few).
    void Group(List<Collectible> items, ref int next, int count, float x)
    {
        if (items.Count == 0) return;
        for (int i = 0; i < count; i++, next++)
        {
            var item = next < items.Count ? items[next] : Instantiate(items[0]);
            CenterAt(item.transform, new Vector2(x + (i - (count - 1) * 0.5f) * 0.6f, groundTop + 0.6f));
        }
    }

    static IEnumerable<Transform> SignsInScene()
    {
        string[] names = { "sign", "sign - danger ahead", "sign - hilltop" };
        foreach (var name in names)
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == name) { yield return t; break; }
    }

    /// Moves the finish house and its trigger together, standing on the floor with the house's right side at
    /// `right`. Only house sprites next to the trigger count: each level also has a decoration house at the start
    /// (plant-house) that must stay where it is. Returns where the house's left side ends up.
    float MoveHouse(StoryChapterFinish finish, float right)
    {
        var trigger = finish.GetComponent<Collider2D>().bounds;
        var group = new List<Transform> { finish.transform };
        Renderer main = null;
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (!t.name.ToLowerInvariant().Contains("house")) continue;
            var r = t.GetComponent<Renderer>();
            var b = r ? r.bounds : new Bounds(t.position, Vector3.one);
            if (Mathf.Abs(b.center.x - trigger.center.x) > b.extents.x + trigger.extents.x + 2f) continue;   // not at the finish
            group.Add(t);
            if (r && (main == null || r.bounds.size.sqrMagnitude > main.bounds.size.sqrMagnitude)) main = r;
        }
        var anchor = main ? main.bounds : trigger;
        var delta = new Vector3(right - anchor.max.x, groundTop - anchor.min.y, 0f);
        foreach (var t in group)
            if (!HasAncestorIn(t, group)) t.position += delta;
        return anchor.min.x + delta.x;
    }

    static bool HasAncestorIn(Transform t, List<Transform> group)
    {
        for (var p = t.parent; p != null; p = p.parent)
            if (group.Contains(p)) return true;
        return false;
    }

    /// Hides solid props (rocks, crates...) standing in the course's way.
    void RemoveBlockingProps(FoxyController foxy, StoryChapterFinish finish, float from, float to)
    {
        var lane = new Bounds(new Vector3((from + to) * 0.5f, groundTop + 5f), new Vector3(to - from, 9.8f, 1f));
        foreach (var c in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (c.isTrigger || c is TilemapCollider2D || c.GetComponent<Tilemap>() || c.GetComponent<CompositeCollider2D>()) continue;
            if (c.transform.IsChildOf(foxy.transform) || c.transform.IsChildOf(finish.transform)) continue;
            if (c.GetComponentInParent<EnemyBase>() || c.name.ToLowerInvariant().Contains("house")) continue;
            if (c.bounds.Intersects(lane)) c.gameObject.SetActive(false);
        }
    }

    void StandOnGround(Transform t, float x)
    {
        var r = t.GetComponentInChildren<Renderer>();
        if (r == null) return;
        var b = r.bounds;
        t.position += new Vector3(x - b.center.x, groundTop - b.min.y, 0f);
    }

    static void CenterAt(Transform t, Vector2 point)
    {
        var r = t.GetComponentInChildren<Renderer>();
        Vector3 center = r ? r.bounds.center : t.position;
        t.position += (Vector3)(point - (Vector2)center);
    }
}

/// In a skill test scene, a small reminder at the top of the screen (SkillTestScene.Status: its keys).
public sealed class SkillTestLabel : MonoBehaviour
{
    Text label;
    GameObject panel;

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 1f;

        var back = new GameObject("Skill Test", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        back.rectTransform.SetParent(transform, false);
        back.rectTransform.anchorMin = back.rectTransform.anchorMax = back.rectTransform.pivot = new Vector2(0.5f, 1f);
        back.rectTransform.anchoredPosition = new Vector2(0f, -8f);   // top centre, clear of Helper's window
        back.rectTransform.sizeDelta = new Vector2(360f, 32f);
        back.sprite = Resources.Load<Sprite>("ShopUI/textfield_berry");
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = 1.5f;
        back.raycastTarget = false;
        panel = back.gameObject;

        label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.rectTransform.SetParent(back.rectTransform, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = Resources.Load<Font>("ShopUI/Monogram Bitmap");
        label.fontSize = 32;
        label.alignment = TextAnchor.MiddleCenter;
        label.alignByGeometry = true;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.color = new Color32(122, 42, 78, 255);
        label.raycastTarget = false;
        label.gameObject.AddComponent<BitmapTextPixelScale>();
        Refresh();
    }

    void Update() => Refresh();

    void Refresh()
    {
        bool show = SkillTestScene.Active;
        if (panel.activeSelf != show) panel.SetActive(show);
        if (!show) return;
        string text = SkillTestScene.Status;
        if (label.text != text)
        {
            label.text = text;
            // 12 canvas units per letter (6 px monospace font at 2x), plus the frame's sides
            ((RectTransform)panel.transform).sizeDelta = new Vector2(Mathf.Max(360f, text.Length * 12f + 48f), 32f);
        }
    }
}
#endif
