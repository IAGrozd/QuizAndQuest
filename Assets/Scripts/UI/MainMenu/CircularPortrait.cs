using UnityEngine;
using UnityEngine.UI;

// Keep the original square button hit area and clip only the portrait inside the gold rim.
public sealed class CircularPortrait : BaseMeshEffect
{
    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount != 4) return;
        UIVertex lo = default, hi = default;
        mesh.PopulateUIVertex(ref lo, 0);
        mesh.PopulateUIVertex(ref hi, 2);
        var center = (lo.position + hi.position) * .5f;
        var size = hi.position - lo.position;
        float radius = Mathf.Min(size.x, size.y) * .475f;
        if (radius <= 0) return;
        var uvCenter = (lo.uv0 + hi.uv0) * .5f;
        var uvSize = hi.uv0 - lo.uv0;
        mesh.Clear();
        mesh.AddVert(center, lo.color, uvCenter);
        const int segments = 64;
        for (int i = 0; i < segments; i++)
        {
            float angle = -2f * Mathf.PI * i / segments;
            var delta = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
            var uv = new Vector2(uvCenter.x + uvSize.x * delta.x / size.x,
                                 uvCenter.y + uvSize.y * delta.y / size.y);
            mesh.AddVert(center + delta, lo.color, uv);
            mesh.AddTriangle(0, i + 1, (i + 1) % segments + 1);
        }
    }
}
