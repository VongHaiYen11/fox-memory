using UnityEngine;
using UnityEngine.Tilemaps;

/// Smoothly follows Foxy with a little look-ahead, clamped to the level's tilemaps horizontally
/// and to [minY, maxTop] vertically so the camera never shows past the background.
[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    public Transform target;
    public Vector2 offset = new Vector2(0f, 2f);
    public float lookAhead = 2f;
    [Tooltip("Extra look-ahead at top speed, as a share of Look Ahead: the faster Foxy runs (boost, Endless speed-up), " +
             "the further ahead the camera looks.")]
    public float speedLookAhead = 0.75f;
    [Tooltip("Running speeds between which the extra look-ahead grows from none to all (world units / s).")]
    public Vector2 speedLookRange = new Vector2(7.5f, 11f);
    public float smoothTime = 0.18f;
    [Tooltip("Lowest world Y the bottom of the view may show.")]
    public float minBottom = 0.25f;
    [Tooltip("Highest world Y the top of the view may show (top of the sky background).")]
    public float maxTop = 15f;
    [Tooltip("Let the view rise above Max Top wherever solid tiles reach that high, so Foxy stays on screen " +
             "while standing / jumping on the highest tiles. Above the tiles' height the camera stops following.")]
    public bool extendTopOverTiles = false;
    [Tooltip("How far above the highest tile in view the top of the view may go (Foxy's height + a full double jump).")]
    public float tileHeadroom = 8f;
    [Tooltip("Optional: the view never shows past this background's edges (left, right, top, bottom), " +
             "whatever the other limits allow.")]
    public SpriteRenderer limitToBackground;
    [Tooltip("At start, put invisible solid walls on the camera's limits: left, right, and a ceiling at the top " +
             "(the background's top when Limit To Background is set, otherwise Max Top). The bottom stays open so " +
             "pits still work. Foxy and enemies can't go past them.")]
    public bool wallsAtLimits = false;
    public float wallThickness = 2f;
    [Tooltip("Endless Mode: no left/right limits from the tilemaps (the level keeps growing). The left limit " +
             "is set while playing through SetLeftLimit; there is no right limit and no level walls.")]
    public bool unboundedX = false;

    Camera cam;
    Rigidbody2D targetBody;
    Vector3 velocity;
    Vector3 smoothPosition;   // the followed position, before any shake
    float shakeAmount, shakeTime, shakeLeft;
    float minX = float.NegativeInfinity, maxX = float.PositiveInfinity;
    float currentLook;
    // Highest solid-tile top per world column (index = column - columnStart); NegativeInfinity = no tile.
    float[] columnTop;
    int columnStart;

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    void Start()
    {
        if (target == null)
        {
            var foxy = FindAnyObjectByType<FoxyController>();
            if (foxy) target = foxy.transform;
        }

        bool any = false;
        var b = new Bounds();
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            if (tm.GetUsedTilesCount() == 0) continue;
            tm.CompressBounds();
            var lb = tm.localBounds;
            var wb = new Bounds(tm.transform.TransformPoint(lb.center), Vector3.Scale(lb.size, tm.transform.lossyScale));
            if (!any) { b = wb; any = true; } else b.Encapsulate(wb);
        }
        if (any && !unboundedX) { minX = b.min.x; maxX = b.max.x; }
        if (extendTopOverTiles && any) BuildColumnTops(b);
        if (wallsAtLimits && !unboundedX) BuildWalls();

        if (target) transform.position = Clamp(Desired(0f));
        smoothPosition = transform.position;
    }

    /// Cuts straight to the target (a respawn at a checkpoint) instead of panning there.
    public void SnapToTarget(Vector2 position)
    {
        if (target == null) return;
        var sr = target.GetComponent<SpriteRenderer>();
        currentLook = sr && sr.flipX ? -lookAhead : lookAhead;
        velocity = Vector3.zero;
        transform.position = lastShaken = smoothPosition = Clamp(Desired(position, currentLook));
    }

    /// Shakes the main camera (if it follows with this component): `amount` world units, fading out over `time`.
    public static void ShakeMain(float amount, float time)
    {
        var cam = Camera.main;
        var follow = cam ? cam.GetComponent<CameraFollow2D>() : null;
        if (follow) follow.Shake(amount, time);
    }

    public void Shake(float amount, float time)
    {
        if (shakeLeft > 0f && shakeAmount * (shakeLeft / shakeTime) > amount) return;   // a bigger one is still playing
        shakeAmount = amount;
        shakeTime = shakeLeft = Mathf.Max(0.01f, time);
    }

    /// Endless Mode: the view never shows anything left of x (the start of the oldest chunk still placed).
    public void SetLeftLimit(float x) => minX = x;

    Vector3 Desired(float look) => Desired(target.position, look);

    Vector3 Desired(Vector2 position, float look) =>
        new Vector3(position.x + offset.x + look, position.y + offset.y, transform.position.z);

    Vector3 Clamp(Vector3 p)
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        float left = minX, right = maxX, bottom = minBottom, top;
        if (limitToBackground)
        {
            var bg = limitToBackground.bounds;
            left = Mathf.Max(left, bg.min.x);
            right = Mathf.Min(right, bg.max.x);
            bottom = Mathf.Max(bottom, bg.min.y);
        }
        if (right - left > halfW * 2f) p.x = Mathf.Clamp(p.x, left + halfW, right - halfW);
        top = TopLimit(p.x, halfW);
        if (limitToBackground) top = Mathf.Min(top, limitToBackground.bounds.max.y);
        float lo = bottom + halfH, hi = Mathf.Max(lo, top - halfH);
        p.y = Mathf.Clamp(p.y, lo, hi);
        return p;
    }

    /// Invisible walls on the same left / right / top limits the view is clamped to (created at runtime).
    void BuildWalls()
    {
        float left = minX, right = maxX, top = maxTop, bottom = minBottom;
        if (limitToBackground)
        {
            var bg = limitToBackground.bounds;
            left = Mathf.Max(left, bg.min.x);
            right = Mathf.Min(right, bg.max.x);
            top = bg.max.y;
            bottom = Mathf.Max(bottom, bg.min.y);
        }
        if (float.IsInfinity(left) || float.IsInfinity(right))
        {
            Debug.LogWarning("[CameraFollow2D] No tilemaps / background to place the level walls on.");
            return;
        }

        var root = new GameObject("Level Walls (runtime)").transform;
        float t = wallThickness, below = 20f;   // side walls reach well below the ground so nothing slips under them
        float wallH = top - bottom + below + t;
        float wallY = (top + t + bottom - below) * 0.5f;
        Wall(root, "Left Wall", new Vector2(left - t * 0.5f, wallY), new Vector2(t, wallH));
        Wall(root, "Right Wall", new Vector2(right + t * 0.5f, wallY), new Vector2(t, wallH));
        Wall(root, "Ceiling", new Vector2((left + right) * 0.5f, top + t * 0.5f), new Vector2(right - left + 2f * t, t));
    }

    static void Wall(Transform parent, string name, Vector2 center, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.AddComponent<BoxCollider2D>().size = size;   // no Rigidbody2D: a static, solid collider
    }

    /// Highest Y the top of the view may reach with the camera centred at x.
    float TopLimit(float x, float halfW)
    {
        float top = maxTop;
        if (columnTop == null) return top;
        int from = Mathf.FloorToInt(x - halfW) - columnStart, to = Mathf.CeilToInt(x + halfW) - columnStart;
        for (int i = Mathf.Max(0, from); i <= Mathf.Min(columnTop.Length - 1, to); i++)
            if (!float.IsNegativeInfinity(columnTop[i])) top = Mathf.Max(top, columnTop[i] + tileHeadroom);
        return top;
    }

    /// Records the highest solid tile in every 1-unit column. Only tilemaps with a TilemapCollider2D count
    /// (things Foxy can stand on); if none have one, all tilemaps are used.
    void BuildColumnTops(Bounds levelBounds)
    {
        var maps = FindObjectsByType<Tilemap>(FindObjectsSortMode.None);
        var solid = System.Array.FindAll(maps, m => m.GetComponent<TilemapCollider2D>() != null);
        if (solid.Length > 0) maps = solid;

        columnStart = Mathf.FloorToInt(levelBounds.min.x);
        columnTop = new float[Mathf.CeilToInt(levelBounds.max.x) - columnStart + 1];
        for (int i = 0; i < columnTop.Length; i++) columnTop[i] = float.NegativeInfinity;

        foreach (var tm in maps)
        {
            if (tm.GetUsedTilesCount() == 0) continue;
            foreach (var cell in tm.cellBounds.allPositionsWithin)
            {
                if (!tm.HasTile(cell)) continue;
                Vector3 lo = tm.CellToWorld(cell), hi = tm.CellToWorld(cell + new Vector3Int(1, 1, 0));
                float top = Mathf.Max(lo.y, hi.y);
                int a = Mathf.FloorToInt(Mathf.Min(lo.x, hi.x)) - columnStart, b = Mathf.CeilToInt(Mathf.Max(lo.x, hi.x)) - columnStart - 1;
                for (int i = Mathf.Max(0, a); i <= Mathf.Min(columnTop.Length - 1, b); i++)
                    if (top > columnTop[i]) columnTop[i] = top;
            }
        }
    }

    void LateUpdate()
    {
        if (target == null) return;
        var sr = target.GetComponent<SpriteRenderer>();
        if (!targetBody || targetBody.transform != target) targetBody = target.GetComponent<Rigidbody2D>();
        float speed = targetBody ? Mathf.Abs(targetBody.linearVelocity.x) : 0f;
        float look = lookAhead * (1f + speedLookAhead * Mathf.InverseLerp(speedLookRange.x, speedLookRange.y, speed));
        float wantLook = sr && sr.flipX ? -look : look;
        currentLook = Mathf.MoveTowards(currentLook, wantLook, lookAhead * 2f * Time.deltaTime);
        var goal = Clamp(Desired(currentLook));
        // Something else moved the camera (a cutscene, a level script): follow on from there.
        if ((transform.position - lastShaken).sqrMagnitude > 0.0001f) smoothPosition = transform.position;
        smoothPosition = Vector3.SmoothDamp(smoothPosition, goal, ref velocity, smoothTime);

        var shake = Vector3.zero;
        if (shakeLeft > 0f)
        {
            shakeLeft -= Time.unscaledDeltaTime;
            float k = shakeAmount * Mathf.Clamp01(shakeLeft / shakeTime);
            shake = new Vector3(Random.Range(-k, k), Random.Range(-k, k), 0f);
            const float ppu = 16f;   // whole art pixels, so the pixel art doesn't shimmer
            shake.x = Mathf.Round(shake.x * ppu) / ppu;
            shake.y = Mathf.Round(shake.y * ppu) / ppu;
        }
        transform.position = lastShaken = smoothPosition + shake;
    }

    Vector3 lastShaken;
}
