using UnityEngine;
using UnityEngine.UI;

// Project the beams onto the hero preview using the camera that renders it.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SynergyBeams : MaskableGraphic
{
    private Camera source;
    private SynergyBeamAnchor[] anchors;
    private bool classSynergy;
    private Color beamColor;
    private RawImage preview;

    public void Bind(RawImage image, bool byClass)
    {
        preview = image;
        classSynergy = byClass;
        anchors = FindObjectsByType<SynergyBeamAnchor>(FindObjectsInactive.Include);
        foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include))
            if (cam.targetTexture != null && cam.targetTexture == image.texture) { source = cam; break; }
    }

    private BossCombat boss;
    private BattleUnit unit;
    private BattleCharacterMovement movement;

    public static void CreateBossAura(BossCombat owner)
    {
        var root = new GameObject("Boss aura", typeof(RectTransform), typeof(Canvas));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        // Keep the beam in world units regardless of the model's import scale.
        root.transform.localScale = Vector3.one * .01f;
        root.transform.position = owner.transform.position + Vector3.up * .09f;
        root.transform.SetParent(owner.transform, true);
        var graphic = root.AddComponent<SynergyBeams>();
        graphic.rectTransform.sizeDelta = new Vector2(560, 800);
        graphic.raycastTarget = false;
        graphic.source = canvas.worldCamera;
        graphic.boss = owner;
        graphic.beamColor = owner.spellColor;
    }

    private void LateUpdate()
    {
        if (boss)
        {
            if (!unit) unit = boss.GetComponent<BattleUnit>();
            if (!movement) movement = boss.GetComponent<BattleCharacterMovement>();
            if (unit && !unit.IsAlive)
            {
                gameObject.SetActive(false);
                return;
            }
            if (source) transform.rotation = source.transform.rotation;
        }
        SetVerticesDirty();
    }

    private Vector2 Project(Vector3 world)
    {
        Vector3 p = source.WorldToViewportPoint(world);
        var rect = preview.rectTransform;
        Vector2 local = Rect.NormalizedToPoint(rect.rect, Rect.PointToNormalized(preview.uvRect, p));
        return rectTransform.InverseTransformPoint(rect.TransformPoint(local));
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (boss)
        {
            // A ranged counter can be performed without leaving the spawn point.
            if (movement && movement.IsOnAttackRun) return;
            if (unit && (!unit.IsAlive || unit.Animation?.Current is
                BattleCharacterAnimator.Motion.Attack or BattleCharacterAnimator.Motion.CounterAttack
                or BattleCharacterAnimator.Motion.Ability or BattleCharacterAnimator.Motion.Death)) return;
            DrawPool(mesh);
            DrawBeam(mesh, Vector2.zero, 405f, 440f, Time.time);
            return;
        }
        if (!source || anchors == null || !preview) return;
        for (int i = 0; i < anchors.Length; i++)
        {
            var anchor = anchors[i];
            if (!anchor || !anchor.isActiveAndEnabled || anchor.gameObject.scene != gameObject.scene) continue;
            beamColor = classSynergy ? anchor.classColor : anchor.knowledgeColor;
            Vector3 point = anchor.transform.position;
            Vector2 origin = Project(point);
            float h = Project(point + source.transform.up * anchor.height).y - origin.y;
            float w = Project(point + source.transform.right * anchor.width).x - origin.x;
            DrawBeam(mesh, origin, w, h, Time.unscaledTime + i * 2.1f);
        }
    }

    private void DrawBeam(VertexHelper mesh, Vector2 origin, float w, float h, float time)
    {
        float pulse = 0.9f + 0.1f * Mathf.Sin(time * 2f);
        // Feather both sides of the cone, and fade its upper edge to zero.
        Ray(mesh, origin, w * 0.5f, w * 0.7f, h, 0, 0.55f * pulse);
        for (int j = -3; j <= 3; j++)
        {
            float drift = 0.025f * Mathf.Sin(time * 1.5f + j);
            Vector2 basePoint = origin + new Vector2(j * w * 0.14f, w * (0.004f * j * j - 0.02f));
            Ray(mesh, basePoint, w * 0.055f,
                w * 0.09f, h * (0.85f + 0.11f * Mathf.Sin(time + j)), w * (j * 0.055f + drift), 0.65f * pulse);
        }
        Glow(mesh, origin, w * 0.5f, w * 0.13f, pulse);
        for (int j = 0; j < 12; j++)
        {
            float t = Mathf.Repeat(time * 0.32f + j * 0.618f, 1f);
            float x = Mathf.Sin(j * 41f + t) * (0.43f + t * 0.13f);
            Vector2 pos = origin + new Vector2(x * w, h * t * 0.85f);
            Glow(mesh, pos, 3f, 7f, Mathf.Sin(t * Mathf.PI));
        }
    }

    // Keep the pool parallel to the floor while the rays face the camera.
    private void DrawPool(VertexHelper mesh)
    {
        const int steps = 48;
        float radius = 2.05f + .07f * Mathf.Sin(Time.time * 2f);
        for (int i = 0; i <= steps; i++)
        {
            float angle = 2f * Mathf.PI * i / steps;
            Vector3 edge = transform.InverseTransformVector(
                new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
            int first = mesh.currentVertCount;
            Vertex(mesh, Vector3.zero, .98f);
            Vertex(mesh, edge * .72f, .52f);
            Vertex(mesh, edge * .78f, .95f);
            Vertex(mesh, edge, 0f);
            if (i == 0) continue;
            for (int j = first; j < first + 3; j++)
            {
                mesh.AddTriangle(j - 4, j - 3, j + 1);
                mesh.AddTriangle(j - 4, j + 1, j);
            }
        }
    }

    private void Vertex(VertexHelper mesh, Vector3 p, float alpha)
    {
        Color c = beamColor;
        c.a *= alpha;
        mesh.AddVert(p, c, Vector2.zero);
    }

    private void Ray(VertexHelper mesh, Vector2 start, float bottom, float top, float h, float lean, float alpha)
    {
        int first = mesh.currentVertCount;
        // A soft ramp through the pool of light avoids a hard horizontal seam.
        for (int row = 0; row <= 7; row++)
        {
            float t = row == 0 ? -0.045f : row == 1 ? 0f : row == 2 ? 0.055f : (row - 2) / 5f;
            float fade = row == 0 ? 0f : row == 1 ? 0.48f : (1f - t) * (1f - t);
            float radius = Mathf.Lerp(bottom, top, t);
            for (int col = -2; col <= 2; col++)
            {
                float x = col * 0.5f;
                Vertex(mesh, start + new Vector2(lean * t + x * radius, h * t),
                    alpha * (1f - x * x) * fade);
                if (row == 0 || col == -2) continue;
                int k = first + row * 5 + col + 2;
                mesh.AddTriangle(k - 6, k - 1, k);
                mesh.AddTriangle(k - 6, k, k - 5);
            }
        }
    }

    private void Glow(VertexHelper mesh, Vector2 center, float rx, float ry, float alpha)
    {
        int first = mesh.currentVertCount;
        Vertex(mesh, center, alpha);
        for (int i = 0; i <= 20; i++)
        {
            float a = i * Mathf.PI / 10f;
            Vertex(mesh, center + new Vector2(rx * Mathf.Cos(a), ry * Mathf.Sin(a)), 0f);
            if (i > 0) mesh.AddTriangle(first, first + i + 1, first + i);
        }
    }
}
