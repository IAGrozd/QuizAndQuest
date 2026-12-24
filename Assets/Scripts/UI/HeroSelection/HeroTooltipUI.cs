using TMPro;
using UnityEngine;

public class HeroTooltipUI : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text detailsText;
    [SerializeField] private Vector2 offset = new Vector2(20f, -20f);

    private RectTransform rectTransform;
    private Canvas parentCanvas;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        parentCanvas = GetComponentInParent<Canvas>();
        Hide();
    }

    public void Show(HeroDefinition hero, Vector2 screenPosition)
    {
        if (hero == null) return;

        if (titleText != null)
            titleText.text = $"{hero.Name} ({hero.Class})";

        if (detailsText != null)
        {
            int maxHp = hero.Stats != null ? hero.Stats.MaxHp : 0;
            int attack = hero.Stats != null ? hero.Stats.AttackDamage : 0;
            int manaCost = hero.Stats != null ? hero.Stats.SpecialManaCost : 0;

            string reaction = hero.Defense != null ? hero.Defense.Reaction : "-";
            string abilityId = hero.SpecialAbility != null && !string.IsNullOrWhiteSpace(hero.SpecialAbility.Id)
                ? hero.SpecialAbility.Id
                : "None";

            detailsText.text =
                $"Knowledge: {hero.Knowledge}\n" +
                $"HP: {maxHp} | Attack: {attack} | Mana: {manaCost}\n" +
                $"Defense: {reaction}\n" +
                $"Ability: {abilityId}";
        }

        gameObject.SetActive(true);
        UpdatePosition(screenPosition);
    }

    public void UpdatePosition(Vector2 screenPosition)
    {
        if (parentCanvas == null) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentCanvas.transform as RectTransform,
            screenPosition + offset,
            parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : parentCanvas.worldCamera,
            out Vector2 localPoint
        );

        rectTransform.anchoredPosition = localPoint;
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}