using UnityEngine;

public static class MenuTooltipPosition
{
    public static void Beside(RectTransform tip, RectTransform icon, Canvas canvas, float gap)
    {
        if (!tip || !icon || !canvas) return;
        var root = (RectTransform)canvas.rootCanvas.transform;
        var bounds = root.rect;
        var size = tip.rect.size * (tip.lossyScale.x / root.lossyScale.x);
        var right = root.InverseTransformPoint(icon.TransformPoint(new Vector2(icon.rect.xMax, icon.rect.center.y)));
        // Keep the description beside the whole grid so it cannot hide adjacent counts.
        var panel = tip.parent as RectTransform;
        float x = right.x + gap;
        if (panel && icon.IsChildOf(panel))
        {
            float outside = root.InverseTransformPoint(panel.TransformPoint(panel.rect.max)).x + gap;
            if (outside + size.x <= bounds.xMax) x = outside;
        }
        if (x + size.x > bounds.xMax)
            x = root.InverseTransformPoint(icon.TransformPoint(icon.rect.min)).x - gap - size.x;
        x = Mathf.Clamp(x, bounds.xMin, bounds.xMax - size.x);
        float y = Mathf.Clamp(right.y - size.y / 2, bounds.yMin, bounds.yMax - size.y);
        tip.position = root.TransformPoint(new Vector2(x, y) + Vector2.Scale(tip.pivot, size));
    }
}
