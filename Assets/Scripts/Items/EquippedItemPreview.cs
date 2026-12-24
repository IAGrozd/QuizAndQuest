using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class EquippedItemPreview : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField, Range(0, QuizItemInventory.SlotCount - 1)] private int slot;
    [SerializeField] private Image icon;
    [SerializeField] private RectTransform tooltip;
    [SerializeField] private TMP_Text description;
    private QuizItemInventory inventory;
    private bool hovered;

    private void Start()
    {
        inventory = QuizItemBootstrap.Ensure();
        if (inventory == null) return;
        inventory.Changed += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        var item = inventory.Catalog.Find(inventory.EquippedAt(slot));
        icon.sprite = item?.Icon;
        icon.enabled = icon.sprite != null;
        if (!hovered) return;
        tooltip.gameObject.SetActive(item != null);
        if (item == null) return;
        description.text = QuizItemLoadoutUI.TooltipText(item);
        tooltip.SetAsLastSibling();
        PositionTooltip();
    }

    private void PositionTooltip()
    {
        var canvas = (RectTransform)tooltip.GetComponentInParent<Canvas>().rootCanvas.transform;
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(canvas, transform);
        var rect = canvas.rect;
        Vector2 size = tooltip.rect.size * (tooltip.lossyScale.x / canvas.lossyScale.x);
        float x = Mathf.Clamp(bounds.center.x, rect.xMin + size.x / 2, rect.xMax - size.x / 2);
        float y = bounds.max.y + 12 + size.y / 2;
        if (y + size.y / 2 > rect.yMax) y = bounds.min.y - 12 - size.y / 2;
        tooltip.position = canvas.TransformPoint(new Vector3(x, y, 0));
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        if (inventory != null) Refresh();
    }

    public void OnPointerExit(PointerEventData eventData) => Hide();
    private void OnDisable() => Hide();

    private void Hide()
    {
        if (hovered && tooltip != null) tooltip.gameObject.SetActive(false);
        hovered = false;
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.Changed -= Refresh;
    }
}
