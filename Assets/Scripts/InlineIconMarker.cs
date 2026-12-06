using UnityEngine;
using UnityEngine.UI;

/// Finds where an inline icon goes inside a Text. The text holds a placeholder written in the marker colour
/// (MarkerTag), which is invisible; after the other mesh effects (pixel scaling) have run, this records the
/// placeholder's box in the Text's local space so an Image can be put on top of it.
[RequireComponent(typeof(Text))]
public sealed class InlineIconMarker : BaseMeshEffect
{
    /// Rich-text placeholder for one icon: two invisible characters in the marker colour.
    public const string MarkerTag = "<color=#FF00FF00>##</color>";

    public bool Found { get; private set; }
    public Vector2 Center { get; private set; }

    public override void ModifyMesh(VertexHelper vertices)
    {
        Found = false;
        if (!IsActive()) return;
        var vertex = new UIVertex();
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            var c = vertex.color;
            if (c.a != 0 || c.r < 250 || c.g > 5 || c.b < 250) continue;
            min = Vector2.Min(min, vertex.position);
            max = Vector2.Max(max, vertex.position);
            Found = true;
        }
        if (Found) Center = (min + max) * 0.5f;
    }
}
