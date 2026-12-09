using System;
using System.Collections.Generic;
using UnityEngine;

/// Tiny procedural pixel sprites for game-feel effects (dust, sparkles, petals, fireflies, seeds, the best-distance
/// flag). Made in code at 16 px per unit and point-filtered, so they sit on the same pixel grid as the game's art
/// without any new asset files. Each sprite is made once and cached.
public static class PixelSprites
{
    public const float PixelsPerUnit = 16f;
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    /// A solid square of `size` pixels (3 = a small plus, so it reads round).
    public static Sprite Dot(int size) => Get("dot" + size, () => size >= 3
        ? FromRows(".#.", "###", ".#.")
        : FromRows(size == 2 ? new[] { "##", "##" } : new[] { "#" }));

    /// A four-point twinkle.
    public static Sprite Sparkle => Get("sparkle", () => FromRows(
        "..#..",
        "..#..",
        "##.##",
        "..#..",
        "..#.."));

    public static Sprite SmallSparkle => Get("sparkle_s", () => FromRows(".#.", "#.#", ".#."));

    public static Sprite Petal => Get("petal", () => FromRows(".##", "###", "##."));

    /// A bright core with a soft half-alpha cross around it.
    public static Sprite Firefly => Get("firefly", () => FromRows(".+.", "+#+", ".+."));

    public static Sprite Seed => Get("seed", () => FromRows("+.+", ".#.", "+.+"));

    static Sprite Get(string key, Func<Sprite> make)
    {
        if (!cache.TryGetValue(key, out var s) || s == null) cache[key] = s = make();
        return s;
    }

    /// White pixels from rows of text, top row first: '#' = opaque, '+' = half alpha, anything else = clear.
    /// Tint them with the SpriteRenderer's colour.
    static Sprite FromRows(params string[] rows)
    {
        int h = rows.Length, w = rows[0].Length;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[h - 1 - y][x];
                px[y * w + x] = new Color32(255, 255, 255, (byte)(c == '#' ? 255 : c == '+' ? 128 : 0));
            }
        return Make(px, w, h, new Vector2(0.5f, 0.5f));
    }

    /// Best-distance flag: a wooden pole with a golden pennant, `frame` 0-2 waving. Pivot at the foot of the pole.
    public static Sprite Flag(int frame) => Get("flag" + frame, () => MakeFlag(frame,
        new Color32(242, 184, 64, 255), new Color32(206, 132, 40, 255), new Color32(255, 226, 140, 255)));

    /// Checkpoint flag, same shape: a pale pennant until Foxy reaches it, then berry red.
    public static Sprite CheckpointFlag(int frame, bool reached) => Get((reached ? "cp_on" : "cp_off") + frame, () =>
        reached
            ? MakeFlag(frame, new Color32(222, 78, 78, 255), new Color32(168, 48, 56, 255), new Color32(255, 140, 128, 255))
            : MakeFlag(frame, new Color32(214, 204, 186, 255), new Color32(160, 148, 132, 255), new Color32(240, 234, 222, 255)));

    static Sprite MakeFlag(int frame, Color32 cloth, Color32 clothDark, Color32 clothLight)
    {
        const int w = 14, h = 30;
        var px = new Color32[w * h];
        var pole = new Color32(92, 58, 38, 255);
        var poleLight = new Color32(150, 104, 66, 255);
        void Set(int x, int y, Color32 c) { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c; }

        for (int y = 0; y < h - 1; y++) { Set(1, y, pole); Set(2, y, poleLight); }
        Set(1, h - 1, clothLight); Set(2, h - 1, clothLight);   // the knob on top
        Set(0, 0, pole); Set(3, 0, pole);                       // a little foot

        // Pennant: 11 px long, tapering from 8 px tall at the pole to 2 at the tip, its rows shifted by a wave.
        for (int x = 0; x < 11; x++)
        {
            int half = Mathf.RoundToInt(Mathf.Lerp(4f, 1f, x / 10f));
            int wave = Mathf.RoundToInt(Mathf.Sin((x * 0.7f) - frame * 2.1f) * (x / 10f) * 1.4f);
            int mid = h - 6 + wave;
            for (int dy = -half; dy < half; dy++)
            {
                var c = dy == half - 1 ? clothLight : dy == -half ? clothDark : cloth;
                Set(3 + x, mid + dy, c);
            }
        }
        return Make(px, w, h, new Vector2(1.5f / w, 0f));
    }

    static Sprite Make(Color32[] px, int w, int h, Vector2 pivot)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "PixelFx"
        };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
    }
}

/// One pooled, world-space particle system for all the little pixel effects in a scene. Positions snap to the
/// 16 px grid, sprites never rotate, and particles fade out over the end of their life, so the effects stay
/// in the same crisp pixel style as the art. Created on first use; it goes away with its scene.
public class PixelParticles : MonoBehaviour
{
    public struct Spec
    {
        public Sprite sprite;
        public Color color;
        public float life;
        public float gravity;      // world units / s², down
        public float drag;         // fraction of speed lost per second
        public float sway;         // sideways wobble (units)
        public float swayFreq;     // wobbles per second
        public float twinkle;      // 0..1: how much alpha pulses (fireflies)
        public float fadeIn;       // seconds
        public int order;          // sorting order (Default layer)
    }

    struct Particle
    {
        public SpriteRenderer sr;
        public Spec spec;
        public Vector2 pos, vel;
        public float age, phase;
    }

    const int MaxParticles = 220;
    static PixelParticles instance;
    readonly List<Particle> live = new List<Particle>();
    readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();

    public static PixelParticles Instance
    {
        get
        {
            if (!instance) instance = new GameObject("Pixel Particles").AddComponent<PixelParticles>();
            return instance;
        }
    }

    public int Count => live.Count;

    public void Emit(in Spec spec, Vector2 position, Vector2 velocity)
    {
        if (spec.sprite == null || spec.life <= 0f) return;
        if (live.Count >= MaxParticles) Release(0);

        var sr = free.Count > 0 ? free.Pop() : NewRenderer();
        sr.gameObject.SetActive(true);
        sr.sprite = spec.sprite;
        sr.sortingOrder = spec.order;
        var p = new Particle { sr = sr, spec = spec, pos = position, vel = velocity, phase = UnityEngine.Random.value * 6.283f };
        Apply(ref p);
        live.Add(p);
    }

    SpriteRenderer NewRenderer()
    {
        var go = new GameObject("Pixel");
        go.transform.SetParent(transform, false);
        return go.AddComponent<SpriteRenderer>();
    }

    void Release(int index)
    {
        var sr = live[index].sr;
        live.RemoveAt(index);
        if (sr) { sr.gameObject.SetActive(false); free.Push(sr); }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var p = live[i];
            p.age += dt;
            if (p.age >= p.spec.life || !p.sr) { Release(i); continue; }
            p.vel.y -= p.spec.gravity * dt;
            if (p.spec.drag > 0f) p.vel *= Mathf.Max(0f, 1f - p.spec.drag * dt);
            p.pos += p.vel * dt;
            Apply(ref p);
            live[i] = p;
        }
    }

    static void Apply(ref Particle p)
    {
        var s = p.spec;
        float t = p.age / s.life;
        float alpha = s.color.a;
        if (t > 0.6f) alpha *= 1f - (t - 0.6f) / 0.4f;                  // fade over the last 40%
        if (s.fadeIn > 0f && p.age < s.fadeIn) alpha *= p.age / s.fadeIn;
        if (s.twinkle > 0f) alpha *= 1f - s.twinkle * (0.5f + 0.5f * Mathf.Sin(p.age * 5f + p.phase));
        p.sr.color = new Color(s.color.r, s.color.g, s.color.b, alpha);

        var pos = p.pos;
        if (s.sway > 0f) pos.x += Mathf.Sin(p.age * s.swayFreq * 6.283f + p.phase) * s.sway;
        float ppu = PixelSprites.PixelsPerUnit;
        p.sr.transform.position = new Vector3(Mathf.Round(pos.x * ppu) / ppu, Mathf.Round(pos.y * ppu) / ppu, 0f);
    }
}
