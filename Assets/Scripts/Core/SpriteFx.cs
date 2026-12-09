using UnityEngine;

/// Plays a one-shot frame sequence (enemy death puff, item pick-up sparkle) and then removes itself.
public class SpriteFx : MonoBehaviour
{
    Sprite[] frames;
    float fps;
    float t;
    SpriteRenderer sr;

    public static void Spawn(Sprite[] frames, Vector3 position, float fps, int sortingOrder)
    {
        if (frames == null || frames.Length == 0) return;
        var go = new GameObject("FX");
        go.transform.position = position;
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        renderer.sortingOrder = sortingOrder;
        var fx = go.AddComponent<SpriteFx>();
        fx.frames = frames;
        fx.fps = fps;
        fx.sr = renderer;
    }

    void Update()
    {
        t += Time.deltaTime;
        int i = (int)(t * fps);
        if (i >= frames.Length) { Destroy(gameObject); return; }
        sr.sprite = frames[i];
    }
}
