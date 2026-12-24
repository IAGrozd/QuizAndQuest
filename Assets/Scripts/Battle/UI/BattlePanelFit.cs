using UnityEngine;

// Keep the combat prompts clear of the item bar on smaller screens.
[RequireComponent(typeof(RectTransform))]
public sealed class BattlePanelFit : MonoBehaviour
{
    [SerializeField] Vector2 referenceSize = new Vector2(1240, 900);

    static readonly System.Collections.Generic.HashSet<BattlePanelFit> modals = new();
    public static bool ModalVisible => modals.Count != 0;
    [SerializeField] bool allowsTargetHover;
    [SerializeField] bool usePrefabScale;
    void OnEnable()
    {
        if (!allowsTargetHover) modals.Add(this);
        Fit();
    }
    void OnDisable() => modals.Remove(this);
    void OnRectTransformDimensionsChange() => Fit();

    void Fit()
    {
        if (usePrefabScale || !isActiveAndEnabled || !(transform.parent is RectTransform parent)) return;
        var size = parent.rect.size;
        if (size.x <= 0 || size.y <= 0) return;
        float scale = Mathf.Min(1f, Mathf.Min(size.x / referenceSize.x, size.y / referenceSize.y));
        transform.localScale = Vector3.one * scale;
    }
}
