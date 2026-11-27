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
    public float smoothTime = 0.18f;
    [Tooltip("Lowest world Y the bottom of the view may show.")]
    public float minBottom = 0.25f;
    [Tooltip("Highest world Y the top of the view may show (top of the sky background).")]
    public float maxTop = 15f;

    Camera cam;
    Vector3 velocity;
    float minX = float.NegativeInfinity, maxX = float.PositiveInfinity;
    float currentLook;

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
        if (any) { minX = b.min.x; maxX = b.max.x; }

        if (target) transform.position = Clamp(Desired(0f));
    }

    Vector3 Desired(float look)
    {
        var p = target.position;
        return new Vector3(p.x + offset.x + look, p.y + offset.y, transform.position.z);
    }

    Vector3 Clamp(Vector3 p)
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        if (maxX - minX > halfW * 2f) p.x = Mathf.Clamp(p.x, minX + halfW, maxX - halfW);
        float lo = minBottom + halfH, hi = Mathf.Max(lo, maxTop - halfH);
        p.y = Mathf.Clamp(p.y, lo, hi);
        return p;
    }

    void LateUpdate()
    {
        if (target == null) return;
        var sr = target.GetComponent<SpriteRenderer>();
        float wantLook = sr && sr.flipX ? -lookAhead : lookAhead;
        currentLook = Mathf.MoveTowards(currentLook, wantLook, lookAhead * 2f * Time.deltaTime);
        var goal = Clamp(Desired(currentLook));
        transform.position = Vector3.SmoothDamp(transform.position, goal, ref velocity, smoothTime);
    }
}
