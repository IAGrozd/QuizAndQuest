using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Hover descriptions for the existing HeroSelectionPanel/ItemsToolTip/Text (TMP).
// Installed automatically by HeroSelectionUI; no extra scene components needed.
[DisallowMultipleComponent]
public sealed class HeroSelectionTooltip : MonoBehaviour
{
    [SerializeField] private float tooltipGap = 12f;
    private GameObject tooltip;
    private TMP_Text tooltipText;
    private RectTransform tooltipRect;
    private RectTransform hoveredIcon;
    private Canvas rootCanvas;
    private string hoveredHeroId;
    private int hoveredSlot = -1;

    public void Configure(IList<HeroSelectionUI.HeroButtonEntry> entries, Transform heroesContentRoot)
    {
        // HeroSelectionUI lives on Canvas, while the actual hero UI lives in a
        // sibling panel. Resolve that panel through the already assigned Content,
        // otherwise Canvas's first ItemsToolTip could belong to the ITEM menu.
        Transform heroPanel = FindHeroesPanel(heroesContentRoot);
        if (heroPanel == null)
        {
            Debug.LogError("HeroSelectionTooltip: HeroesSelectionPanel not found from HeroesScrollView/Viewport/Content. Assign Content Root in HeroSelectionUI.", this);
            return;
        }

        Transform tooltipTransform = FindDeep(heroPanel, "ItemsToolTip") ??
                                     FindDeep(heroPanel, "ItemsTooltip") ??
                                     FindDeep(heroPanel, "HeroesToolTip") ??
                                     FindDeep(heroPanel, "HeroesTooltip");
        if (tooltipTransform == null)
        {
            Debug.LogError("HeroSelectionTooltip: Hero panel has no ItemsToolTip object.", heroPanel);
            return;
        }
        tooltip = tooltipTransform.gameObject;
        tooltipRect = tooltipTransform as RectTransform;
        Canvas canvas = tooltipTransform.GetComponentInParent<Canvas>(true);
        rootCanvas = canvas != null ? canvas.rootCanvas : null;
        Transform textTransform = FindDeep(tooltipTransform, "Text");
        tooltipText = textTransform != null ? textTransform.GetComponent<TMP_Text>() :
                      tooltipTransform.GetComponentInChildren<TMP_Text>(true);
        if (tooltipText == null)
        {
            Debug.LogWarning("HeroSelectionTooltip: ItemsToolTip needs a Text (TMP) child.", this);
            return;
        }
        tooltipText.raycastTarget = false;
        tooltipText.textWrappingMode = TextWrappingModes.Normal;
        foreach (Graphic graphic in tooltip.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        tooltip.SetActive(false);

        foreach (HeroSelectionUI.HeroButtonEntry entry in entries)
        {
            if (entry == null || entry.Button == null || string.IsNullOrEmpty(entry.HeroId)) continue;
            HeroSelectionTooltipRelay relay = entry.Button.GetComponent<HeroSelectionTooltipRelay>();
            if (relay == null) relay = entry.Button.gameObject.AddComponent<HeroSelectionTooltipRelay>();
            relay.Configure(this, entry.HeroId, -1);
        }

        foreach (var slot in heroPanel.GetComponentsInChildren<SelectedHeroButton>(true))
        {
            var relay = slot.GetComponent<HeroSelectionTooltipRelay>();
            if (relay == null) relay = slot.gameObject.AddComponent<HeroSelectionTooltipRelay>();
            relay.Configure(this, null, slot.SelectionIndex);
        }
    }

    private static Transform FindHeroesPanel(Transform content)
    {
        for (Transform current = content; current != null; current = current.parent)
        {
            // Avoid searching Canvas: there may also be SelectedItemsPanel/ItemsToolTip.
            if (current.name.Equals("HeroesSelectionPanel", StringComparison.OrdinalIgnoreCase) ||
                current.name.Equals("HeroSelectionPanel", StringComparison.OrdinalIgnoreCase))
                return current;
        }
        return null;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name.Equals(name, StringComparison.OrdinalIgnoreCase)) return root;
        foreach (Transform child in root)
        {
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    public void Show(string fixedId, int slot, RectTransform icon)
    {
        string id = fixedId;
        GameManager manager = GameManager.Instance;
        if (slot >= 0)
        {
            HeroSelectionSlot selected = manager != null ? manager.GetSelectedHero(manager.PartyIndexForPortrait(slot)) : null;
            id = selected != null ? selected.HeroId : null;
        }
        if (tooltip == null || tooltipText == null || manager == null || manager.Data == null ||
            string.IsNullOrEmpty(id) || !manager.Data.Heroes.TryGetValue(id, out HeroDefinition hero))
        {
            Hide();
            return;
        }

        hoveredIcon = icon;
        hoveredHeroId = fixedId;
        hoveredSlot = slot;
        string island = hero.Knowledge == "Art & Culture" ? "Art" : hero.Knowledge;
        tooltipText.text = manager.Progress.Reached(hero.Knowledge) ? BuildDescription(hero)
            : $"You have to go to the {island} island first.";
        tooltip.SetActive(true);
        PositionTooltip();
    }

    public void Hide()
    {
        hoveredHeroId = null;
        hoveredSlot = -1;
        if (tooltip != null) tooltip.SetActive(false);
    }

    private void OnDisable() { Hide(); }

    private void LateUpdate()
    {
        if (tooltip == null || !tooltip.activeInHierarchy) return;
        // Selected party slots can change while hovered: refresh their description.
        if (hoveredSlot >= 0)
        {
            int slot = hoveredSlot;
            Show(null, slot, hoveredIcon);
        }
        else if (!string.IsNullOrEmpty(hoveredHeroId)) PositionTooltip();
    }

    private void PositionTooltip() =>
        MenuTooltipPosition.Beside(tooltipRect, hoveredIcon, rootCanvas, tooltipGap);

    private static string BuildDescription(HeroDefinition h)
    {
        string heroClass = string.IsNullOrWhiteSpace(h.Class) ? "Hero" : h.Class;
        string knowledge = string.IsNullOrWhiteSpace(h.Knowledge) ? "Unknown" : h.Knowledge;
        return heroClass + ":\nKnowledge: " + knowledge;
    }

}

public sealed class HeroSelectionTooltipRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private HeroSelectionTooltip owner;
    private string id;
    private int slot;

    public void Configure(HeroSelectionTooltip tooltip, string heroId, int slotIndex)
    {
        owner = tooltip;
        id = heroId;
        slot = slotIndex;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (owner != null) owner.Show(id, slot, (RectTransform)transform);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (owner != null) owner.Hide();
    }

    private void OnDisable()
    {
        if (owner != null) owner.Hide();
    }
}
