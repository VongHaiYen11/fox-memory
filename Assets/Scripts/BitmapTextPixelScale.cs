using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public sealed class BitmapTextPixelScale : BaseMeshEffect
{
    [SerializeField] private bool allowHalfSteps;
    [SerializeField] private bool wrapAtPixelSize;

    private Text label;
    private float lastCanvasScale;
    private TextGenerator wrappedText;
    private UIVertex[] wrappedQuad;

    public void SetHalfSteps(bool enabled)
    {
        if (allowHalfSteps == enabled)
            return;

        allowHalfSteps = enabled;
        graphic.SetVerticesDirty();
    }

    /// Regenerates wrapped text at whole-pixel scale, so multi-line text stays crisp.
    public void SetWrapAtPixelSize(bool enabled)
    {
        if (wrapAtPixelSize == enabled)
            return;

        wrapAtPixelSize = enabled;
        graphic.SetVerticesDirty();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        label = GetComponent<Text>();
        lastCanvasScale = 0f;
        Canvas.preWillRenderCanvases += RefreshCanvasScale;
    }

    protected override void OnDisable()
    {
        Canvas.preWillRenderCanvases -= RefreshCanvasScale;
        base.OnDisable();
    }

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive() || vertices.currentVertCount == 0 || label.canvas == null ||
            label.canvas.renderMode != RenderMode.ScreenSpaceOverlay ||
            label.font == null || label.font.dynamic || label.font.fontSize <= 0)
            return;

        var rect = label.rectTransform;
        float canvasScale = label.canvas.scaleFactor;
        float pixelsPerTexel = label.fontSize * canvasScale / label.font.fontSize;
        if (pixelsPerTexel <= 0f)
            return;

        int stepsPerPixel = allowHalfSteps ? 2 : 1;
        if (wrapAtPixelSize && label.horizontalOverflow == HorizontalWrapMode.Wrap)
        {
            int steps = Mathf.Max(stepsPerPixel, Mathf.RoundToInt(pixelsPerTexel * stepsPerPixel));
            pixelsPerTexel = (float)steps / stepsPerPixel;
            RebuildWrappedText(vertices, rect.rect.size, canvasScale / pixelsPerTexel);
            if (vertices.currentVertCount == 0)
                return;
        }

        var vertex = new UIVertex();
        Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            minimum = Vector2.Min(minimum, vertex.position);
            maximum = Vector2.Max(maximum, vertex.position);
        }

        Vector2 center = (minimum + maximum) * 0.5f;
        Vector2 size = maximum - minimum;
        if (size.x <= 0f || size.y <= 0f)
            return;

        // Fit against the whole rect, not distances from the text's centre: the bitmap font has no ascent, so
        // top-aligned text pokes out above its rect and used to be shrunk to the smallest size because of it.
        // Text that pokes out but fits is moved back inside instead.
        var bounds = rect.rect;
        float fitScale = Mathf.Min(bounds.width / size.x, bounds.height / size.y);
        float requestedSteps = pixelsPerTexel * stepsPerPixel;
        int nearest = Mathf.RoundToInt(requestedSteps);
        int largestThatFits = Mathf.FloorToInt(requestedSteps * fitScale + 0.0001f);
        float scale = Mathf.Max(stepsPerPixel, Mathf.Min(nearest, largestThatFits)) / requestedSteps;

        Vector2 scaledMin = center + (minimum - center) * scale;
        Vector2 scaledMax = center + (maximum - center) * scale;
        Vector2 inside = new Vector2(ShiftInside(scaledMin.x, scaledMax.x, bounds.xMin, bounds.xMax),
            ShiftInside(scaledMin.y, scaledMax.y, bounds.yMin, bounds.yMax));

        vertices.PopulateUIVertex(ref vertex, 0);
        Vector2 first = center + inside + ((Vector2)vertex.position - center) * scale;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(first));
        Vector2 snapped = new Vector2(Mathf.Round(screen.x), Mathf.Round(screen.y));
        Vector2 adjustment = (snapped - screen) / canvasScale;
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            Vector2 position = center + inside + ((Vector2)vertex.position - center) * scale + adjustment;
            Vector2 relativePixels = (position - first - adjustment) * canvasScale;
            position = first + adjustment + new Vector2(
                Mathf.Round(relativePixels.x), Mathf.Round(relativePixels.y)) / canvasScale;
            vertex.position = new Vector3(position.x, position.y, vertex.position.z);
            vertices.SetUIVertex(vertex, i);
        }
    }

    /// How far to move a span [min, max] so it lies inside [lower, upper]; 0 if it already does or is too big to fit.
    private static float ShiftInside(float min, float max, float lower, float upper)
    {
        if (max - min > upper - lower)
            return 0f;
        if (min < lower)
            return lower - min;
        if (max > upper)
            return upper - max;
        return 0f;
    }

    private void RebuildWrappedText(VertexHelper vertices, Vector2 size, float pixelsPerUnit)
    {
        wrappedText ??= new TextGenerator();
        wrappedQuad ??= new UIVertex[4];
        var settings = label.GetGenerationSettings(size);
        settings.scaleFactor = pixelsPerUnit;
        wrappedText.Populate(label.text, settings);
        var generated = wrappedText.verts;
        vertices.Clear();
        for (int i = 0; i + 3 < generated.Count; i += 4)
        {
            for (int j = 0; j < wrappedQuad.Length; j++)
            {
                wrappedQuad[j] = generated[i + j];
                wrappedQuad[j].position /= pixelsPerUnit;
            }
            vertices.AddUIVertexQuad(wrappedQuad);
        }
    }

    private void RefreshCanvasScale()
    {
        if (label.canvas == null || Mathf.Approximately(lastCanvasScale, label.canvas.scaleFactor))
            return;

        lastCanvasScale = label.canvas.scaleFactor;
        label.SetVerticesDirty();
    }
}
