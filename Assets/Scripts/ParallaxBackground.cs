using UnityEngine;

/// Parallax: each background layer moves along with the camera by its own factor
/// (0 = stays fixed in the world like the level, 1 = moves exactly with the camera, so it looks infinitely far).
/// Layers are where they were placed in the editor while the camera is at Reference Point.
[DefaultExecutionOrder(100)]   // after CameraFollow2D has moved the camera this frame
public class ParallaxBackground : MonoBehaviour
{
    [System.Serializable]
    public class Layer
    {
        public Transform transform;
        [Range(0f, 1f)] public float factor;
        [System.NonSerialized] public Vector3 start;
    }

    public Camera targetCamera;
    [Tooltip("Camera position at which every layer sits exactly where it was placed in the editor.")]
    public Vector2 referencePoint;
    [Tooltip("Also follow the camera up and down (by the same factor).")]
    public bool vertical = true;
    [Tooltip("Round layer positions to whole pixels at this PPU (0 = off), so pixel art stays crisp.")]
    public float pixelsPerUnit = 16f;
    public Layer[] layers;

    void Start()
    {
        if (!targetCamera) targetCamera = Camera.main;
        foreach (var l in layers)
            if (l.transform) l.start = l.transform.position;
    }

    void LateUpdate()
    {
        if (!targetCamera) return;
        Vector2 moved = (Vector2)targetCamera.transform.position - referencePoint;
        foreach (var l in layers)
        {
            if (!l.transform) continue;
            var p = l.start;
            p.x += moved.x * l.factor;
            if (vertical) p.y += moved.y * l.factor;
            if (pixelsPerUnit > 0f)
            {
                p.x = Mathf.Round(p.x * pixelsPerUnit) / pixelsPerUnit;
                p.y = Mathf.Round(p.y * pixelsPerUnit) / pixelsPerUnit;
            }
            l.transform.position = p;
        }
    }
}
