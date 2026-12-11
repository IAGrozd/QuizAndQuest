using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class HeroAvatarHoverButton : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
{
    [SerializeField] private Button button;
    [SerializeField] private Image avatarImage;
    [SerializeField] private GameObject lockedOverlay;

    private HeroDefinition hero;
    private HeroTooltipUI tooltip;
    private bool isHovering;

    private void Awake()
    {
        if (button == null)
            button = GetComponent<Button>();
    }

    public void Bind(
        HeroDefinition heroData,
        Sprite avatarSprite,
        HeroTooltipUI tooltipUI,
        Action<HeroDefinition> onClickCallback = null)
    {
        hero = heroData;
        tooltip = tooltipUI;

        if (avatarImage != null)
        {
            avatarImage.sprite = avatarSprite;
            avatarImage.enabled = avatarSprite != null;
        }

        if (lockedOverlay != null)
            lockedOverlay.SetActive(!heroData.UnlockedByDefault);

        if (button != null)
        {
            button.interactable = heroData.UnlockedByDefault;
            button.onClick.RemoveAllListeners();
            if (onClickCallback != null)
                button.onClick.AddListener(() => onClickCallback(hero));
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!isHovering && hero != null && tooltip != null)
        {
            isHovering = true;
            tooltip.Show(hero, eventData.position);
        }
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        if (isHovering && tooltip != null)
            tooltip.UpdatePosition(eventData.position);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;
        if (tooltip != null)
            tooltip.Hide();
    }

    private void OnDisable()
    {
        isHovering = false;
        if (tooltip != null)
            tooltip.Hide();
    }
}