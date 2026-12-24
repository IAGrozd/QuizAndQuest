using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class HeroSynergyBadge : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private bool byClass;
    [SerializeField] private CanvasGroup badge;
    [SerializeField] private Text explanation;
    [SerializeField] private SynergyBeams beams;
    [SerializeField] private RawImage preview;
    [SerializeField] private Color tint;
    private GameManager manager;
    private bool active;
    private Vector2 restingPosition;
    private RectTransform badgeRect;

    private void Start()
    {
        badgeRect = (RectTransform)transform;
        restingPosition = badgeRect.anchoredPosition;
        manager = GameManager.Instance;
        if (manager == null) return;
        manager.OnHeroSelectionChanged += Refresh;
        beams.Bind(preview, byClass);
        Refresh();
    }

    private void Refresh()
    {
        string value = PartySynergy.SharedValue(manager, byClass);
        active = value != null;
        bool both = active && PartySynergy.SharedValue(manager, !byClass) != null;
        float offset = both ? (badgeRect.rect.width + 20f) * .5f : 0f;
        badgeRect.anchoredPosition = restingPosition + Vector2.right * (byClass ? offset : -offset);
        badge.alpha = active ? 1f : 0f;
        badge.blocksRaycasts = active;
        badge.interactable = active;
        beams.gameObject.SetActive(active);
        explanation.transform.parent.gameObject.SetActive(false);
        if (!active) return;
        explanation.text = byClass
            ? $"All three heroes share the same class: {value}.\n<b>+{PartySynergy.DamageBonus}% damage</b> while all three are alive."
            : $"All three heroes share a subject: {value}.\n<b>+20% maximum mana</b> while all three are alive.";
        explanation.color = Color.Lerp(tint, Color.white, 0.72f);
    }

    public void OnPointerEnter(PointerEventData data)
    {
        if (active) explanation.transform.parent.gameObject.SetActive(true);
    }

    public void OnPointerExit(PointerEventData data) => HideTooltip();
    private void OnDisable() => HideTooltip();

    private void HideTooltip()
    {
        if (explanation != null) explanation.transform.parent.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (manager != null) manager.OnHeroSelectionChanged -= Refresh;
    }
}
