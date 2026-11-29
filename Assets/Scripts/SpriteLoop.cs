using UnityEngine;

/// Plays a looping frame animation on this object's SpriteRenderer (e.g. the hourglass's falling sand).
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteLoop : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 6f;
    [Tooltip("Start at a random frame so copies next to each other don't animate in sync.")]
    public bool randomStart = true;

    SpriteRenderer sr;
    float t;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (randomStart && frames != null && frames.Length > 0) t = Random.Range(0, frames.Length) / fps;
    }

    void Update()
    {
        if (frames == null || frames.Length == 0 || fps <= 0f) return;
        t += Time.deltaTime;
        sr.sprite = frames[(int)(t * fps) % frames.Length];
    }
}
