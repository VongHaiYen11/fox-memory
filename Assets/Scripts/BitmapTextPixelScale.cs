using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public sealed class BitmapTextPixelScale : BaseMeshEffect
{
    private Text label;
    private float lastCanvasScale;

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

        var bounds = rect.rect;
        float width = 2f * Mathf.Min(center.x - bounds.xMin, bounds.xMax - center.x);
        float height = 2f * Mathf.Min(center.y - bounds.yMin, bounds.yMax - center.y);
        float fitScale = Mathf.Min(width / size.x, height / size.y);
        int nearest = Mathf.RoundToInt(pixelsPerTexel);
        int largestThatFits = Mathf.FloorToInt(pixelsPerTexel * fitScale + 0.0001f);
        float scale = Mathf.Max(1, Mathf.Min(nearest, largestThatFits)) / pixelsPerTexel;

        vertices.PopulateUIVertex(ref vertex, 0);
        Vector2 first = center + ((Vector2)vertex.position - center) * scale;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(first));
        Vector2 snapped = new Vector2(Mathf.Round(screen.x), Mathf.Round(screen.y));
        Vector2 adjustment = (snapped - screen) / canvasScale;
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            Vector2 position = center + ((Vector2)vertex.position - center) * scale + adjustment;
            Vector2 relativePixels = (position - first - adjustment) * canvasScale;
            position = first + adjustment + new Vector2(
                Mathf.Round(relativePixels.x), Mathf.Round(relativePixels.y)) / canvasScale;
            vertex.position = new Vector3(position.x, position.y, vertex.position.z);
            vertices.SetUIVertex(vertex, i);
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
