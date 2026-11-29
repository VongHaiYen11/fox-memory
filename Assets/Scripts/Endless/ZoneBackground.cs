using System;
using System.Collections.Generic;
using UnityEngine;

/// One zone's background for Endless Mode (made by Fox Memory > Endless > 5. Build Zone Backgrounds from the
/// campaign level's own background). Every layer is one repeating "period" of art (Content); copies of it are laid
/// side by side so the layer never runs out, with the same parallax as in the campaign:
///   factor 0 = fixed in the world (scrolls like the ground), 1 = moves with the camera (looks infinitely far).
/// EndlessBackgrounds decides where along the world this zone's background is visible (SetRange) and which zone
/// is drawn on top where two meet (SetOrderBoost).
public class ZoneBackground : MonoBehaviour
{
    [Serializable]
    public class Layer
    {
        public string name;
        [Tooltip("One period of the layer's art. Children are placed at local x 0 .. Period.")]
        public Transform content;
        [Tooltip("Width of one repeat (world units).")]
        public float period = 36f;
        [Tooltip("Sideways parallax: 0 = fixed in the world, 1 = moves with the camera.")]
        [Range(0f, 1f)] public float factorX;
        [Tooltip("Up/down parallax: 0 = fixed in the world, 1 = moves with the camera (always fills the view).")]
        [Range(0f, 1f)] public float factorY;
    }

    public EndlessZone zone;
    [Tooltip("Camera position at which every layer sits where it was in the campaign level.")]
    public Vector2 referencePoint = new Vector2(12.5f, 7.03125f);
    [Tooltip("Round layer positions to whole pixels at this PPU (0 = off), so pixel art stays crisp.")]
    public float pixelsPerUnit = 16f;
    [Tooltip("Highest point of the picture (world y). The camera never looks above it in this zone.")]
    public float top = 20f;
    [Tooltip("Material with the 'Fox Memory/Endless Background Fade' shader (a copy is used per zone).")]
    public Material fadeMaterial;
    public List<Layer> layers = new List<Layer>();

    static readonly int VisMinX = Shader.PropertyToID("_VisMinX");
    static readonly int FadeIn = Shader.PropertyToID("_FadeIn");
    static readonly int VisMaxX = Shader.PropertyToID("_VisMaxX");

    readonly List<List<Transform>> copies = new List<List<Transform>>();
    SpriteRenderer[] renderers;
    int[] baseOrders;
    Material material;
    int boost = int.MinValue;

    void Awake()
    {
        // Enough copies of every layer to cover a wide view plus one period on each side.
        const float coverWidth = 48f;
        foreach (var layer in layers)
        {
            var list = new List<Transform>();
            if (layer.content && layer.period > 0.01f)
            {
                list.Add(layer.content);
                int count = Mathf.CeilToInt(coverWidth / layer.period) + 2;
                for (int i = 1; i < count; i++)
                {
                    var c = Instantiate(layer.content, layer.content.parent, false);
                    c.name = layer.content.name + $" ({i})";
                    list.Add(c);
                }
            }
            copies.Add(list);
        }
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        baseOrders = new int[renderers.Length];
        if (fadeMaterial) material = new Material(fadeMaterial) { name = $"{fadeMaterial.name} ({zone})" };
        for (int i = 0; i < renderers.Length; i++)
        {
            baseOrders[i] = renderers[i].sortingOrder;
            if (material) renderers[i].sharedMaterial = material;
        }
        SetRange(float.NegativeInfinity, 1f, float.PositiveInfinity);
    }

    void OnDestroy()
    {
        if (material) Destroy(material);
    }

    /// Visible from minX (fading in over fadeWidth) up to maxX (world x).
    public void SetRange(float minX, float fadeWidth, float maxX)
    {
        if (!material) return;
        material.SetFloat(VisMinX, float.IsNegativeInfinity(minX) ? -1e7f : minX);
        material.SetFloat(FadeIn, Mathf.Max(0.001f, fadeWidth));
        material.SetFloat(VisMaxX, float.IsPositiveInfinity(maxX) ? 1e7f : maxX);
    }

    /// Raises every sorting order by `amount` (the zone further right is drawn on top where two zones meet).
    public void SetOrderBoost(int amount)
    {
        if (amount == boost) return;
        boost = amount;
        for (int i = 0; i < renderers.Length; i++) renderers[i].sortingOrder = baseOrders[i] + amount;
    }

    /// Places every layer's copies for the camera's current position.
    public void Layout(Camera cam)
    {
        Vector3 c = cam.transform.position;
        float halfW = cam.orthographicSize * cam.aspect;
        for (int l = 0; l < layers.Count; l++)
        {
            var layer = layers[l];
            var list = copies[l];
            if (list.Count == 0) continue;
            float originX = (c.x - referencePoint.x) * layer.factorX;
            float y = (c.y - referencePoint.y) * layer.factorY;
            int first = Mathf.FloorToInt((c.x - halfW - originX) / layer.period) - 1;
            for (int i = 0; i < list.Count; i++)
                list[i].position = Snap(new Vector3(originX + (first + i) * layer.period, y, 0f));
        }
    }

    Vector3 Snap(Vector3 p)
    {
        if (pixelsPerUnit <= 0f) return p;
        p.x = Mathf.Round(p.x * pixelsPerUnit) / pixelsPerUnit;
        p.y = Mathf.Round(p.y * pixelsPerUnit) / pixelsPerUnit;
        return p;
    }
}
