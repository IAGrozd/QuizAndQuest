using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class ReviveIndicator : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private TMP_Text description;
    private int displayedPercent = -1;

    public void Show(int percent)
    {
        if (displayedPercent == percent) return;
        displayedPercent = percent;
        if (percent > 0)
            description.text = $"<b>Resurrection ready</b>\nRevives with {percent}% of max HP when defeated.";
        gameObject.SetActive(percent > 0);
    }

    public void OnPointerEnter(PointerEventData eventData) => description.transform.parent.gameObject.SetActive(true);
    public void OnPointerExit(PointerEventData eventData) => HideTooltip();
    private void OnDisable() => HideTooltip();

    private void HideTooltip()
    {
        if (description != null) description.transform.parent.gameObject.SetActive(false);
    }
}
