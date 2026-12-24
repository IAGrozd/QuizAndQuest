using UnityEngine;

[DisallowMultipleComponent]
public sealed class SynergyBeamAnchor : MonoBehaviour
{
    [Min(0.1f), Tooltip("Full width across the stone in world units.")]
    public float width = 2.56f;
    [Min(0.1f)] public float height = 3.6f;
    public Color knowledgeColor = new Color(1f, 0.82f, 0.02f, 0.8f);
    public Color classColor = new Color(0.66f, 0.16f, 1f, 0.93f);

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = knowledgeColor;
        Vector3 p = transform.position;
        Vector3 edge = Vector3.right * (width * 0.5f);
        Gizmos.DrawLine(p - edge, p + edge);
        Gizmos.DrawLine(p, p + Vector3.up * height);
        Gizmos.DrawLine(p - edge, p - edge * 1.4f + Vector3.up * height);
        Gizmos.DrawLine(p + edge, p + edge * 1.4f + Vector3.up * height);
    }
}
