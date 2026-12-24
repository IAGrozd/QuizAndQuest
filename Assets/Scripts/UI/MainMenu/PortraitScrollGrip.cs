using UnityEngine;
using UnityEngine.UI;

// The pool and frame sprites share a full-length canvas, including transparent padding.
[ExecuteAlways, RequireComponent(typeof(Image))]
public sealed class PortraitScrollGrip : BaseMeshEffect
{
    [SerializeField] RectTransform track;
    [SerializeField, Range(0.01f, 0.25f)] float capFraction = 0.105f;

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || !track || mesh.currentVertCount != 4) return;

        var handle = (RectTransform)transform.parent;
        float length = track.rect.width;
        if (length <= 0) return;
        float half = handle.rect.height * 0.5f;
        var bottom = UIVertex.simpleVert;
        var top = UIVertex.simpleVert;
        var right = UIVertex.simpleVert;
        mesh.PopulateUIVertex(ref bottom, 0);
        mesh.PopulateUIVertex(ref top, 1);
        mesh.PopulateUIVertex(ref right, 2);
        // Unity trims different amounts of transparent space at either end of Pool.
        // Keep those offsets so the tips land inside Holder at both scroll limits.
        float shift = length * 0.5f - half;
        float start = bottom.position.x + shift;
        float end = right.position.x - shift;
        float cap = Mathf.Min((right.position.x - bottom.position.x) * capFraction, (end - start) * 0.5f);
        float leftU = bottom.uv0.x;
        mesh.Clear();
        if (end <= start) return;
        for (int i = 0; i < 4; i++)
        {
            float x = i == 0 ? start : i == 1 ? start + cap : i == 2 ? end - cap : end;
            float u = i == 0 ? 0 : i == 1 ? capFraction : i == 2 ? 1 - capFraction : 1;
            bottom.position.x = top.position.x = x;
            bottom.uv0.x = top.uv0.x = Mathf.Lerp(leftU, right.uv0.x, u);
            mesh.AddVert(bottom);
            mesh.AddVert(top);
            if (i == 0) continue;
            int j = 2 * i;
            mesh.AddTriangle(j - 2, j - 1, j + 1);
            mesh.AddTriangle(j + 1, j, j - 2);
        }
    }

    protected override void OnRectTransformDimensionsChange()
    {
        if (graphic) graphic.SetVerticesDirty();
    }
}
