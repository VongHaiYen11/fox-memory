using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

/// Player 2 in two-player Story Mode: a flying, deep-purple copy of Foxy that builds traps on their turn.
/// Arrows / WASD fly, Q / E switch between the tools the villain can afford (the rest are skipped until
/// there is energy for them), Enter uses the selected tool on the outlined cell in front, Tab ends the turn
/// early. Each tool costs energy; energy refills a little every villain turn.
/// Nothing can be built right next to Foxy or at the chapter finish. The villain only flies through empty
/// space: ground, platforms, enemies, spikes and Foxy block it.
public sealed class VillainController : MonoBehaviour
{
    public enum Tool { Platform, Delete, Spike, Enemy }

    public const int MaxEnergy = 10;
    public const int EnergyPerTurn = 6;
    public static int Cost(Tool tool) => tool switch { Tool.Platform => 1, Tool.Delete => 2, Tool.Spike => 3, _ => 4 };
    public static readonly Color Purple = new Color32(91, 42, 134, 255);

    [Tooltip("Flying speed (units per second).")]
    public float flySpeed = 8f;
    [Tooltip("Nothing can be built or deleted closer than this to Foxy (in cells).")]
    public float noBuildCells = 1.5f;

    public int Energy { get; private set; }
    public Tool Selected { get; private set; }
    /// True when the villain has energy for at least one tool, so `Selected` is usable.
    public bool HasTool => CanUse(Selected);
    public bool CanUse(Tool tool) => Energy >= Cost(tool);
    public bool Controlled { get; private set; }
    /// Feedback for the HUD ("Not enough energy", ...).
    public event Action<string> Message;

    FoxyController foxy;
    SpriteRenderer foxySprite;   // picture bounds: a frozen Foxy's collider is out of the physics world
    CameraFollow2D cameraFollow;
    int controlledFrame = -1;
    SpriteRenderer sr;
    Animator anim;
    Camera cam;
    SpriteRenderer cursor;
    int facing = 1;

    // Level
    Tilemap buildMap;
    readonly List<Tilemap> solidMaps = new List<Tilemap>();
    bool movingDown;   // off the ground: f-02 after flying down, f-01 after flying up
    TileBase platformTile;
    Bounds levelBounds;
    Bounds finishZone;
    bool hasFinish;

    // Things the villain can place, copied from the level's own objects (kept inactive).
    GameObject spikeTemplate;
    readonly List<GameObject> enemyTemplates = new List<GameObject>();
    readonly Dictionary<GameObject, float> lift = new Dictionary<GameObject, float>();
    int nextEnemy;

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int GroundedId = Animator.StringToHash("Grounded");
    static readonly int HurtId = Animator.StringToHash("Hurt");

    // ------------------------------------------------------------------ setup
    public static VillainController Create(FoxyController foxy)
    {
        var go = new GameObject("Villain (Player 2)");
        go.transform.localScale = foxy.transform.localScale;
        var villain = go.AddComponent<VillainController>();
        villain.Init(foxy);
        return villain;
    }

    void Init(FoxyController player)
    {
        foxy = player;
        cam = Camera.main;
        cameraFollow = cam ? cam.GetComponent<CameraFollow2D>() : null;

        var foxySr = foxy.GetComponent<SpriteRenderer>();
        foxySprite = foxySr;
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = foxySr.sprite;
        sr.sortingLayerID = foxySr.sortingLayerID;
        sr.sortingOrder = foxySr.sortingOrder + 1;
        var recolor = Shader.Find("FoxMemory/SpriteRecolor");
        if (recolor) sr.sharedMaterial = new Material(recolor);
        else sr.sharedMaterial = foxySr.sharedMaterial;
        // With the recolour shader the colour is the purple tone; without it, a plain (darker) tint.
        sr.color = recolor ? Purple : new Color(0.62f, 0.42f, 0.95f);

        var foxyAnim = foxy.GetComponent<Animator>();
        anim = gameObject.AddComponent<Animator>();
        anim.runtimeAnimatorController = foxyAnim.runtimeAnimatorController;

        FindLevel();
        StandBesideFoxy();
        BuildTemplates();
        BuildCursor();
        SetControlled(false);
    }

    void FindLevel()
    {
        bool any = false;
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            if (tm.GetUsedTilesCount() == 0) continue;
            tm.CompressBounds();
            var lb = tm.localBounds;
            var wb = new Bounds(tm.transform.TransformPoint(lb.center), Vector3.Scale(lb.size, tm.transform.lossyScale));
            if (!any) { levelBounds = wb; any = true; } else levelBounds.Encapsulate(wb);

            var tc = tm.GetComponent<TilemapCollider2D>();
            if (tc == null || tc.isTrigger) continue;
            solidMaps.Add(tm);
            if (buildMap == null || tm.GetUsedTilesCount() > buildMap.GetUsedTilesCount()) buildMap = tm;
        }
        if (!any) levelBounds = new Bounds(foxy.transform.position, new Vector3(100f, 30f, 0f));
        if (buildMap != null) platformTile = MostCommonSurfaceTile(buildMap);

        var finish = FindAnyObjectByType<StoryChapterFinish>();
        var box = finish ? finish.GetComponent<Collider2D>() : null;
        if (box) { finishZone = box.bounds; hasFinish = true; }
    }

    /// Start of the match and of every villain turn: stand on the ground right beside Foxy, facing them.
    /// Always on Foxy's left. Near the level's left edge (where the camera stops: Foxy starts 2.5 from it in
    /// Chapter 2, 3.8 in Chapter 3) Foxy is first moved right to make room. Only a wall on the left (no room even
    /// then) puts Shade on Foxy's right.
    void StandBesideFoxy()
    {
        MakeRoomOnFoxysLeft();
        Vector3 left = SpotBesideFoxy(-1), right = SpotBesideFoxy(+1);
        bool useLeft = IsFree(left, overlapFoxy: true) || !IsFree(right, overlapFoxy: true);
        transform.position = useLeft ? left : right;
        facing = useLeft ? 1 : -1;
        sr.flipX = facing < 0;
        // Still blocked on both sides (e.g. a low ceiling): rise to the first free spot.
        for (int i = 0; i < 30 && !IsFree(transform.position, overlapFoxy: true); i++)
            transform.position += new Vector3(0f, buildMap ? CellSize.y : 0.5f, 0f);
    }

    /// Moves Foxy right (onto the ground there) when Shade's spot on their left would be closer than EdgeMargin to
    /// the level's left edge. Foxy stays put if the new spot is inside a wall.
    void MakeRoomOnFoxysLeft()
    {
        var fb = foxySprite.bounds;
        float needed = levelBounds.min.x + EdgeMargin + fb.extents.x + fb.size.x * 1.25f;   // Foxy's centre
        float shift = needed - fb.center.x;
        if (shift <= 0f) return;

        float footOffset = foxy.transform.position.y - fb.min.y;
        var target = foxy.transform.position + new Vector3(shift, 0f, 0f);
        if (GroundTop(target.x, fb.center.y, out float top)) target.y = top + footOffset;
        // Shade's body has Foxy's size, so this also tests Foxy's body at the new spot (walls only).
        if (!IsFree(target, overlapFoxy: true)) return;

        foxy.transform.position = target;
        var body = foxy.GetComponent<Rigidbody2D>();
        if (body) { body.position = target; body.linearVelocity = Vector2.zero; }
        Physics2D.SyncTransforms();
    }

    /// Highest solid tile top under x, scanning down from y.
    bool GroundTop(float x, float y, out float top)
    {
        top = float.NegativeInfinity;
        foreach (var map in solidMaps)
        {
            var cell = map.WorldToCell(new Vector3(x, y, 0f));
            for (int i = 0; i < 40; i++, cell += Vector3Int.down)
            {
                if (!map.HasTile(cell)) continue;
                top = Mathf.Max(top, map.CellToWorld(cell + Vector3Int.up).y);
                break;
            }
        }
        return !float.IsNegativeInfinity(top);
    }

    const float EdgeMargin = 1f;   // Shade's whole sprite stays this far inside the level's (and screen's) edges

    /// Where Shade's feet go on the ground one body-width to that side of Foxy (side -1 = left, +1 = right).
    Vector3 SpotBesideFoxy(int side)
    {
        var fb = foxySprite.bounds;
        float footOffset = foxy.transform.position.y - fb.min.y;   // same sprite and scale as Foxy
        // The whole sprite at least EdgeMargin inside the level (same sprite as Foxy, so the same width).
        float inset = EdgeMargin + fb.extents.x;
        float x = Mathf.Clamp(fb.center.x + side * fb.size.x * 1.25f, levelBounds.min.x + inset, levelBounds.max.x - inset);
        float y = foxy.transform.position.y;                         // fallback (over a pit): Foxy's own height

        // Highest solid tile top under that spot, scanning down from Foxy's middle.
        if (GroundTop(x, fb.center.y, out float best)) y = best + footOffset;
        return ClampPosition(new Vector3(x, y, foxy.transform.position.z));
    }

    /// The tile used most often with nothing above it (the grass top), so new platforms match the chapter.
    static TileBase MostCommonSurfaceTile(Tilemap map)
    {
        var counts = new Dictionary<TileBase, int>();
        TileBase best = null;
        int bestCount = 0;
        foreach (var cell in map.cellBounds.allPositionsWithin)
        {
            var tile = map.GetTile(cell);
            if (tile == null || map.HasTile(cell + Vector3Int.up)) continue;
            counts.TryGetValue(tile, out int n);
            counts[tile] = ++n;
            if (n > bestCount) { bestCount = n; best = tile; }
        }
        return best;
    }

    void BuildTemplates()
    {
        var holder = new GameObject("Villain Templates");
        holder.SetActive(false);   // copies inside stay asleep until placed

        Hazard spike = null;
        foreach (var hazard in FindObjectsByType<Hazard>(FindObjectsSortMode.None))
        {
            if (hazard.GetComponent<Tilemap>() != null || hazard.GetComponent<SpriteRenderer>() == null) continue;
            if (spike == null || hazard.name.ToLowerInvariant().Contains("spike")) spike = hazard;
            if (spike.name.ToLowerInvariant().Contains("spike")) break;
        }
        if (spike) spikeTemplate = CopyTemplate(spike.gameObject, holder.transform);

        WalkerEnemy walker = null;
        FrogEnemy frog = null;
        foreach (var enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
        {
            if (enemy.GetComponent<ItemCarrier>() != null) continue;
            if (walker == null && enemy is WalkerEnemy w) walker = w;
            if (frog == null && enemy is FrogEnemy f) frog = f;
        }
        if (walker) enemyTemplates.Add(CopyTemplate(walker.gameObject, holder.transform));
        if (frog) enemyTemplates.Add(CopyTemplate(frog.gameObject, holder.transform));
    }

    GameObject CopyTemplate(GameObject source, Transform holder)
    {
        var copy = Instantiate(source, holder);
        copy.name = source.name;
        // How far the object's pivot sits above the bottom of its picture, to stand it on a cell floor.
        var r = source.GetComponentInChildren<Renderer>();
        lift[copy] = r ? source.transform.position.y - r.bounds.min.y : 0f;
        return copy;
    }

    void BuildCursor()
    {
        const int size = 16;
        var tex = new Texture2D(size, size) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool edge = x < 1 || y < 1 || x >= size - 1 || y >= size - 1;
                pixels[y * size + x] = edge ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 40);
            }
        tex.SetPixels32(pixels);
        tex.Apply();

        var go = new GameObject("Villain Cursor");
        cursor = go.AddComponent<SpriteRenderer>();
        cursor.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        cursor.sortingLayerID = sr.sortingLayerID;
        cursor.sortingOrder = sr.sortingOrder + 1;
    }

    // ------------------------------------------------------------------ turns
    public void SetControlled(bool on)
    {
        Controlled = on;
        if (on) controlledFrame = Time.frameCount;   // the key that started the turn must not build
        if (cursor) cursor.enabled = on && buildMap != null;
        var c = sr.color;
        sr.color = new Color(c.r, c.g, c.b, on ? 1f : 0.75f);
        if (!on && anim.runtimeAnimatorController) anim.SetFloat(SpeedId, 0f);
    }

    /// Before the villain's turn: start right beside Foxy, wherever they got to.
    public void PrepareTurn() => StandBesideFoxy();

    public void BeginTurn()
    {
        Energy = Mathf.Min(MaxEnergy, Energy + EnergyPerTurn);
        KeepSelectionUsable();
    }

    /// Q / E: the next tool in that direction the villain can afford; tools without energy are skipped.
    void Switch(int direction)
    {
        for (int i = 1; i <= 4; i++)
        {
            var tool = (Tool)(((int)Selected + direction * i + 8) % 4);
            if (CanUse(tool)) { Selected = tool; return; }
        }
    }

    /// If the selected tool costs more than the energy left, move on to the next affordable one.
    void KeepSelectionUsable()
    {
        if (!CanUse(Selected)) Switch(+1);
    }

    void Update()
    {
        if (anim.runtimeAnimatorController)
        {
            anim.SetBool(GroundedId, true);   // shows idle / run instead of the falling pose
            anim.SetBool(HurtId, false);
        }
        if (!Controlled || Time.timeScale <= 0f || Time.frameCount == controlledFrame) return;
        var kb = Keyboard.current;
        if (kb == null) return;

        // Fly
        var move = Vector2.zero;
        if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) move.x -= 1f;
        if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) move.x += 1f;
        if (kb.upArrowKey.isPressed || kb.wKey.isPressed) move.y += 1f;
        if (kb.downArrowKey.isPressed || kb.sKey.isPressed) move.y -= 1f;
        if (move.sqrMagnitude > 1f) move.Normalize();
        transform.position = Fly(transform.position, move * flySpeed * Time.deltaTime);
        if (move.x != 0f) facing = move.x > 0f ? 1 : -1;
        if (move.y != 0f) movingDown = move.y < 0f;   // keeps the last up / down pose while moving sideways
        sr.flipX = facing < 0;
        if (anim.runtimeAnimatorController) anim.SetFloat(SpeedId, move.sqrMagnitude > 0f ? foxy.runSpeed : 0f);

        // Tools
        if (kb.qKey.wasPressedThisFrame) Switch(-1);
        if (kb.eKey.wasPressedThisFrame) Switch(+1);

        if (buildMap == null) return;
        var cell = TargetCell();
        string problem = Check(Selected, cell, out _);
        UpdateCursor(cell, problem == null);

        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            if (problem != null) Message?.Invoke(problem);
            else
            {
                Apply(Selected, cell);
                KeepSelectionUsable();
            }
        }
    }

    // ------------------------------------------------------------------ flying through empty space only
    /// Moves one axis at a time so the villain slides along walls instead of sticking to them.
    Vector3 Fly(Vector3 from, Vector2 delta)
    {
        bool stuck = !IsFree(from);   // e.g. an enemy walked into them: let them move out
        var p = from;
        var x = ClampPosition(p + new Vector3(delta.x, 0f, 0f));
        if (stuck || IsFree(x)) p = x;
        var y = ClampPosition(p + new Vector3(0f, delta.y, 0f));
        if (stuck || IsFree(y)) p = y;
        return p;
    }

    /// Off the ground Shade shows Foxy's jump frame (f-01), like Foxy flying with the red potion; on the ground the
    /// animator's idle / run.
    void LateUpdate()
    {
        if (sr == null || FlyFrame.Up == null) return;
        var feet = new Vector3(transform.position.x, sr.bounds.min.y - 0.1f, 0f);
        foreach (var map in solidMaps)
            if (map != null && map.HasTile(map.WorldToCell(feet)))
                return;
        sr.sprite = FlyFrame.For(movingDown);
    }

    /// The villain's body (the visible part of the Foxy sprite) if they stood at `position`.
    Bounds Body(Vector3 position)
    {
        var b = sr.bounds;
        b.center += position - transform.position;
        b.size = new Vector3(b.size.x * 0.6f, b.size.y * 0.7f, 1f);   // the sprite frame has empty margins
        return b;
    }

    /// True when nothing solid is there: no tile, enemy, spike or Foxy.
    /// No solid tile in Shade's body there, and (unless overlapFoxy) not inside Foxy.
    bool IsFree(Vector3 position, bool overlapFoxy = false)
    {
        var body = Body(position);
        foreach (var map in solidMaps)
        {
            var min = map.WorldToCell(body.min);
            var max = map.WorldToCell(body.max);
            for (int cx = min.x; cx <= max.x; cx++)
                for (int cy = min.y; cy <= max.y; cy++)
                    if (map.HasTile(new Vector3Int(cx, cy, min.z))) return false;
        }
        if (foxySprite && !overlapFoxy)
        {
            var fb = foxySprite.bounds;
            fb.size = new Vector3(fb.size.x * 0.6f, fb.size.y * 0.7f, 1f);
            fb.center = new Vector3(fb.center.x, fb.center.y, body.center.z);
            if (fb.Intersects(body)) return false;
        }
        foreach (var hit in Physics2D.OverlapBoxAll(body.center, body.size, 0f))
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (hit.GetComponentInParent<EnemyBase>() || hit.GetComponentInParent<Hazard>()) return false;
            if (!hit.isTrigger && hit.GetComponent<TilemapCollider2D>() == null) return false;   // other solid props
        }
        return true;
    }

    Vector3 ClampPosition(Vector3 p)
    {
        float halfW = cam ? cam.orthographicSize * cam.aspect : 10f;
        float leash = halfW * 2f;   // about one screen from Foxy, so the traps are where Foxy is going
        float fx = foxy.transform.position.x;
        p.x = Mathf.Clamp(p.x, Mathf.Max(levelBounds.min.x + 0.5f, fx - leash), Mathf.Min(levelBounds.max.x - 0.5f, fx + leash));
        // Stay inside what the camera can show vertically.
        float bottom = Mathf.Max(levelBounds.min.y, cameraFollow ? cameraFollow.minBottom : float.NegativeInfinity) + 0.5f;
        float top = Mathf.Max(levelBounds.max.y, cameraFollow ? cameraFollow.maxTop : levelBounds.max.y) - 0.5f;
        p.y = Mathf.Clamp(p.y, bottom, Mathf.Max(bottom, top));
        return p;
    }

    // ------------------------------------------------------------------ building
    Vector3 CellSize
    {
        get
        {
            var a = buildMap.CellToWorld(Vector3Int.zero);
            var b = buildMap.CellToWorld(new Vector3Int(1, 1, 0));
            return new Vector3(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y), 1f);
        }
    }

    /// The cell just in front of the villain, at their height.
    Vector3Int TargetCell()
    {
        var center = sr.bounds.center;
        return buildMap.WorldToCell(center + new Vector3(facing * CellSize.x, 0f, 0f));
    }

    Bounds CellBounds(Vector3Int cell)
    {
        var size = CellSize;
        return new Bounds(buildMap.GetCellCenterWorld(cell), new Vector3(size.x, size.y, 1f));
    }

    /// Returns why the tool can't be used on the cell (null = it can). `target` is the object Delete would remove.
    string Check(Tool tool, Vector3Int cell, out GameObject target)
    {
        target = null;
        var cb = CellBounds(cell);
        if (Energy < Cost(tool)) return "Not enough energy";

        if (foxySprite)
        {
            var fb = foxySprite.bounds;
            var closest = fb.ClosestPoint(cb.center);
            if (Vector2.Distance(closest, cb.center) < noBuildCells * CellSize.y) return "Too close to Foxy";
        }
        if (hasFinish)
        {
            var zone = finishZone;
            zone.Expand(new Vector3(CellSize.x * 2f, CellSize.y * 2f, 0f));
            zone.center = new Vector3(zone.center.x, zone.center.y, cb.center.z);
            if (zone.Intersects(cb)) return "Can't build at the finish";
        }

        bool hasTile = SolidTileAt(cb.center, out _, out _);
        target = ObjectAt(cb);

        switch (tool)
        {
            case Tool.Delete:
                return target != null || hasTile ? null : "Nothing to delete here";
            case Tool.Platform:
                if (platformTile == null) return "No platform tile in this level";
                return hasTile || target != null ? "Something is already here" : null;
            case Tool.Spike:
                if (spikeTemplate == null) return "No spikes in this level";
                if (hasTile || target != null) return "Something is already here";
                return SolidTileAt(cb.center - new Vector3(0f, CellSize.y, 0f), out _, out _) ? null : "Spikes need ground below";
            default:
                if (enemyTemplates.Count == 0) return "No enemies in this level";
                return hasTile || target != null ? "Something is already here" : null;
        }
    }

    bool SolidTileAt(Vector3 world, out Tilemap map, out Vector3Int cell)
    {
        foreach (var tm in solidMaps)
        {
            var c = tm.WorldToCell(world);
            if (tm.HasTile(c)) { map = tm; cell = c; return true; }
        }
        map = null;
        cell = default;
        return false;
    }

    /// A spike or enemy in the cell. Uses picture bounds: frozen enemies are out of the physics world.
    static GameObject ObjectAt(Bounds cell)
    {
        cell.Expand(new Vector3(-0.2f, -0.2f, 10f));
        foreach (var enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            if (!enemy.IsDead && Overlaps(enemy.gameObject, cell)) return enemy.gameObject;
        foreach (var hazard in FindObjectsByType<Hazard>(FindObjectsSortMode.None))
            if (hazard.GetComponent<Tilemap>() == null && Overlaps(hazard.gameObject, cell)) return hazard.gameObject;
        return null;
    }

    static bool Overlaps(GameObject go, Bounds cell)
    {
        var r = go.GetComponentInChildren<Renderer>();
        if (r == null) return false;
        var b = r.bounds;
        b.center = new Vector3(b.center.x, b.center.y, cell.center.z);
        return b.Intersects(cell);
    }

    void Apply(Tool tool, Vector3Int cell)
    {
        var cb = CellBounds(cell);
        Check(tool, cell, out var target);
        switch (tool)
        {
            case Tool.Platform:
                buildMap.SetTile(cell, platformTile);
                RefreshColliders(buildMap);
                break;

            case Tool.Delete:
                if (target != null)
                {
                    var enemy = target.GetComponent<EnemyBase>();
                    if (enemy) SpriteFx.Spawn(enemy.deathFx, target.transform.position, enemy.deathFxFps, sr.sortingOrder + 1);
                    Destroy(target);
                }
                else if (SolidTileAt(cb.center, out var map, out var tileCell))
                {
                    map.SetTile(tileCell, null);
                    RefreshColliders(map);
                }
                break;

            case Tool.Spike:
                Place(spikeTemplate, cb);
                break;

            case Tool.Enemy:
                var placed = Place(enemyTemplates[nextEnemy % enemyTemplates.Count], cb);
                nextEnemy++;
                var e = placed.GetComponent<EnemyBase>();
                if (e) TwoPlayerMatch.FreezeEnemy(e, true);   // the world is frozen during the villain's turn
                break;
        }
        Energy -= Cost(tool);
        GameAudio.Play(tool == Tool.Delete ? Sfx.Explosion : Sfx.Coin);
    }

    GameObject Place(GameObject template, Bounds cell)
    {
        var pos = new Vector3(cell.center.x, cell.min.y + lift[template], template.transform.position.z);
        var go = Instantiate(template, pos, template.transform.rotation);
        go.name = template.name + " (villain)";
        return go;
    }

    static void RefreshColliders(Tilemap map)
    {
        var tc = map.GetComponent<TilemapCollider2D>();
        if (tc) tc.ProcessTilemapChanges();
        var cc = map.GetComponent<CompositeCollider2D>();
        if (cc) cc.GenerateGeometry();
    }

    void UpdateCursor(Vector3Int cell, bool ok)
    {
        var cb = CellBounds(cell);
        cursor.transform.position = new Vector3(cb.center.x, cb.center.y, 0f);
        cursor.transform.localScale = new Vector3(cb.size.x, cb.size.y, 1f);
        cursor.color = ok ? Color.white : new Color(1f, 0.3f, 0.3f);
    }
}
