using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Added automatically to SelectedItemsPanel by QuizItemAutoInstaller.
// Catalog buttons show ONLY their owned count. Hover shows ItemsToolTip/Text.
public sealed class QuizItemLoadoutUI : MonoBehaviour
{
    [SerializeField] private Transform panelRoot;
    [SerializeField] private Transform equippedHolder;
    [SerializeField] private Transform scrollContent;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private bool cloneListTemplate = true;
    [SerializeField, Min(0)] private float tooltipGap = 12f;

    private static readonly Color CounterColor = new Color32(255, 242, 207, 255);
    private static readonly Color SlotColor = Color.white;

    private QuizItemInventory inventory;
    private GameObject tooltip;
    private TMP_Text tooltipText;
    private RectTransform tooltipRect;
    private RectTransform hoveredIcon;
    private Canvas tooltipCanvas;
    private string hoveredId;
    private bool bound;
    private bool subscribed;
    private readonly List<Button> listButtons = new List<Button>();
    private readonly List<TMP_Text> listCounters = new List<TMP_Text>();
    private readonly List<Button> slotButtons = new List<Button>();
    private readonly List<TMP_Text> slotLabels = new List<TMP_Text>();
    private readonly List<Image> slotIcons = new List<Image>();

    public void Configure(Transform selectedItemsPanel)
    {
        if (selectedItemsPanel != null) panelRoot = selectedItemsPanel;
    }

    private void Start()
    {
        inventory = QuizItemBootstrap.Ensure();
        if (inventory == null)
        {
            Debug.LogError("QuizItemLoadoutUI: Item Inventory unavailable.", this);
            return;
        }
        StartCoroutine(BindWhenAvailable());
    }

    private IEnumerator BindWhenAvailable()
    {
        // Inactive UI / runtime installer: objects can be created or enabled later.
        for (int attempt = 0; attempt < 300 && !bound; attempt++)
        {
            if (panelRoot == null || panelRoot.name != "SelectedItemsPanel")
                panelRoot = FindDeep(transform, "SelectedItemsPanel") ?? FindPanelInLoadedScenes();
            if (panelRoot != null)
            {
                equippedHolder = FindDeep(panelRoot, "ItemHolderBG");
                scrollContent = ResolveContent(panelRoot);
                if (equippedHolder != null && scrollContent != null &&
                    inventory.Catalog != null && inventory.Catalog.All.Count > 0)
                {
                    inventory.Load();
                    BindTooltip();
                    BindSlots();
                    if (BindCatalog())
                    {
                        inventory.Changed += Refresh;
                        subscribed = true;
                        bound = true;
                        Refresh();
                        Debug.Log("QuizItemLoadoutUI ready: " + HierarchyPath(panelRoot) +
                                  ", catalog items=" + inventory.Catalog.All.Count, this);
                        yield break;
                    }
                }
            }
            yield return null;
        }
        if (!bound)
        {
            Debug.LogError("QuizItemLoadoutUI could not bind: Root=" + HierarchyPath(panelRoot) +
                "; ItemHolderBG=" + (equippedHolder != null) +
                "; Content=" + (scrollContent != null) +
                ". Expected a Content object containing ItemHolder_ children.", this);
        }
    }

    // Find the actual item grid by its ItemHolder_ children, not by a fragile
    // ScrollView name. The original prefab calls it "ItemsScrowView" (typo).
    private static Transform ResolveContent(Transform root)
    {
        if (root == null) return null;

        // Prefer a grid inside either ScrollView spelling.
        Transform view = FindDeep(root, "ItemsScrollView") ?? FindDeep(root, "ItemsScrowView");
        if (view != null)
        {
            ScrollRect scroll = view.GetComponent<ScrollRect>();
            if (scroll != null && IsItemGrid(scroll.content)) return scroll.content;

            Transform content = FindDeep(view, "Content");
            if (IsItemGrid(content)) return content;
        }

        // Resilient fallback if the UI objects are renamed or nested differently.
        return FindItemGrid(root);
    }

    private static bool IsItemGrid(Transform candidate)
    {
        if (candidate == null) return false;
        foreach (Transform child in candidate)
            if (child.name.StartsWith("ItemHolder_", StringComparison.Ordinal))
                return true;
        return false;
    }

    private static Transform FindItemGrid(Transform parent)
    {
        if (parent == null) return null;
        if (IsItemGrid(parent)) return parent;
        foreach (Transform child in parent)
        {
            Transform found = FindItemGrid(child);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        foreach (Transform child in root)
        {
            Transform result = FindDeep(child, name);
            if (result != null) return result;
        }
        return null;
    }

    private static Transform FindPanelInLoadedScenes()
    {
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform found = FindDeep(root.transform, "SelectedItemsPanel");
                if (found != null) return found;
            }
        }
        return null;
    }

    private static string HierarchyPath(Transform t)
    {
        if (t == null) return "(null)";
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
        return path;
    }

    private void BindTooltip()
    {
        Transform tool = FindDeep(panelRoot, "ItemsToolTip");
        if (tool == null) tool = FindDeep(panelRoot, "ItemsTooltip");
        if (tool == null)
        {
            Debug.LogWarning("ItemsToolTip was not found. Hover text will be unavailable.", this);
            return;
        }
        tooltip = tool.gameObject;
        tooltipRect = tool as RectTransform;
        tooltipCanvas = tool.GetComponentInParent<Canvas>(true);
        Transform label = FindDeep(tool, "Text");
        tooltipText = label != null ? label.GetComponent<TMP_Text>() : tool.GetComponentInChildren<TMP_Text>(true);
        if (tooltipText == null)
        {
            Debug.LogWarning("ItemsToolTip/Text requires a TextMeshPro text component.", this);
            return;
        }
        tooltipText.textWrappingMode = TextWrappingModes.Normal;
        tooltipText.raycastTarget = false;
        // Tooltip must not steal pointer events from the item being hovered.
        foreach (Graphic g in tooltip.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        tooltip.SetActive(false);
    }

    private static Button EnsureButton(Transform go)
    {
        Button btn = go.GetComponent<Button>();
        if (btn == null) btn = go.gameObject.AddComponent<Button>();
        Graphic graphic = go.GetComponent<Graphic>();
        if (graphic == null) graphic = go.gameObject.AddComponent<Image>();
        btn.targetGraphic = graphic;
        graphic.raycastTarget = true;
        return btn;
    }

    private static TMP_Text AddSlotLabel(Transform parent)
    {
        Transform old = parent.Find("ItemNameAndCount");
        TMP_Text label;
        if (old != null)
            label = old.GetComponent<TMP_Text>() ?? old.gameObject.AddComponent<TextMeshProUGUI>();
        else
        {
            var go = new GameObject("ItemNameAndCount", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            label = go.GetComponent<TMP_Text>();
        }
        RectTransform rect = (RectTransform)label.transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSize = 17; label.fontSizeMin = 12; label.fontSizeMax = 18;
        label.color = SlotColor; label.raycastTarget = false;
        label.gameObject.SetActive(true);
        return label;
    }

    private static TMP_Text EnsureCounter(Transform row)
    {
        Transform existing = FindDeep(row, "ItemCounter");
        TMP_Text counter;
        if (existing != null)
        {
            counter = existing.GetComponent<TMP_Text>() ?? existing.gameObject.AddComponent<TextMeshProUGUI>();
            existing.gameObject.SetActive(true);
        }
        else
        {
            GameObject go = new GameObject("ItemCounter", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(row, false);
            counter = go.GetComponent<TMP_Text>();
        }
        RectTransform rt = (RectTransform)counter.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        counter.alignment = TextAlignmentOptions.BottomRight;
        counter.color = CounterColor;
        counter.fontStyle = FontStyles.Bold;
        counter.margin = new Vector4(0, 0, 4, 2);
        var shadow = counter.GetComponent<Shadow>() ?? counter.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, .95f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        counter.enableAutoSizing = true;
        counter.fontSize = 20; counter.fontSizeMin = 12; counter.fontSizeMax = 22;
        counter.raycastTarget = false;
        return counter;
    }

    private static void HideOldCaptions(Transform row)
    {
        foreach (TMP_Text text in row.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.gameObject.name == "ItemNameAndCount") text.gameObject.SetActive(false);
        }
    }

    private void AttachHover(Transform target, string id)
    {
        QuizItemHoverRelay relay = target.GetComponent<QuizItemHoverRelay>();
        if (relay == null) relay = target.gameObject.AddComponent<QuizItemHoverRelay>();
        relay.Configure(this, id);
    }

    private static Image ItemIcon(Transform parent)
    {
        var existing = parent.Find("ItemIcon");
        if (existing != null) return existing.GetComponent<Image>();
        var icon = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        icon.transform.SetParent(parent, false);
        icon.transform.SetAsFirstSibling();
        icon.rectTransform.anchorMin = Vector2.one * 0.1f;
        icon.rectTransform.anchorMax = Vector2.one * 0.9f;
        icon.rectTransform.sizeDelta = Vector2.zero;
        icon.rectTransform.anchoredPosition = Vector2.zero;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        return icon;
    }

    private void BindSlots()
    {
        slotButtons.Clear(); slotLabels.Clear(); slotIcons.Clear();
        for (int i = 0; i < QuizItemInventory.SlotCount; i++)
        {
            Transform child = equippedHolder.Find("Item_" + (i + 1));
            if (child == null) { Debug.LogWarning("Missing equipped slot Item_" + (i + 1), this); continue; }
            int index = i;
            Button b = EnsureButton(child);
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => inventory.Unequip(index));
            slotButtons.Add(b);
            slotIcons.Add(ItemIcon(child));
            slotLabels.Add(AddSlotLabel(child));
            QuizItemHoverRelay relay = child.GetComponent<QuizItemHoverRelay>();
            if (relay == null) relay = child.gameObject.AddComponent<QuizItemHoverRelay>();
            relay.ConfigureSlot(this, index);
        }
    }

    private bool BindCatalog()
    {
        List<Transform> templates = new List<Transform>();
        foreach (Transform child in scrollContent)
            if (child.name.StartsWith("ItemHolder_", StringComparison.Ordinal)) templates.Add(child);
        if (templates.Count == 0)
        {
            Debug.LogWarning("QuizItemLoadoutUI: No ItemHolder_ template in Content.", this);
            return false;
        }
        listButtons.Clear(); listCounters.Clear();
        for (int i = 0; i < inventory.Catalog.All.Count; i++)
        {
            Transform row = i < templates.Count ? templates[i] :
                (cloneListTemplate ? Instantiate(templates[0].gameObject, scrollContent).transform : null);
            if (row == null) return false;
            row.name = "ItemHolder_" + (i + 1);
            row.gameObject.SetActive(true);
            string id = inventory.Catalog.All[i].Id;
            Button b = EnsureButton(row);
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => EquipNextAvailable(id));
            HideOldCaptions(row);
            var icon = ItemIcon(row);
            icon.sprite = inventory.Catalog.All[i].Icon;
            icon.enabled = icon.sprite != null;
            listButtons.Add(b);
            listCounters.Add(EnsureCounter(row));
            AttachHover(row, id);
        }
        for (int i = inventory.Catalog.All.Count; i < templates.Count; i++) templates[i].gameObject.SetActive(false);
        return true;
    }

    private void EquipNextAvailable(string id)
    {
        for (int i = 0; i < QuizItemInventory.SlotCount; i++)
        {
            if (!string.IsNullOrEmpty(inventory.EquippedAt(i))) continue;
            if (!inventory.Equip(i, id)) ShowStatus("No unreserved copies of " + id);
            return;
        }
        ShowStatus("All four slots are full. Click a slot to remove its item.");
    }

    private void ShowStatus(string message)
    {
        if (statusText != null) statusText.text = message;
        else Debug.Log(message, this);
    }

    public void HoverEnter(string id, RectTransform icon)
    {
        if (tooltip == null || tooltipText == null || inventory == null) return;
        var item = inventory.Catalog.Find(id);
        if (item == null) return;
        hoveredId = id;
        hoveredIcon = icon;
        tooltipText.text = TooltipText(item);
        tooltip.SetActive(true);
        PositionTooltip();
    }

    private void LateUpdate()
    {
        if (tooltip != null && tooltip.activeInHierarchy && !string.IsNullOrEmpty(hoveredId))
            PositionTooltip();
    }

    // Convert mouse coordinates to the tooltip PARENT's local space.
    // Changing only anchoredPosition.y keeps the designed horizontal placement.
    private void PositionTooltip() =>
        MenuTooltipPosition.Beside(tooltipRect, hoveredIcon, tooltipCanvas, tooltipGap);

    public void HoverExit(string id)
    {
        if (hoveredId != id) return;
        hoveredId = null;
        if (tooltip != null) tooltip.SetActive(false);
    }

    public string ItemAtSlot(int slot) => inventory == null ? null : inventory.EquippedAt(slot);

    public static string TooltipText(QuizItemCatalog.Item item)
    {
        switch (item.Effect)
        {
            case "RemoveHalfWrongAnswers": return "Remove half the wrong answers.";
            case "RemoveOneWrongAnswer": return "Remove one wrong answer.";
            case "HighlightCorrectAnswer": return "Reveal the correct answer.";
            case "DamageMultiplier": return "Deal " + item.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x damage on your next attack.";
            case "GrantExtraTurn": return "Give one hero an extra turn.";
            case "IncomingDamageMultiplier": return "Take " + Mathf.RoundToInt((1f - item.Value) * 100f) + "% less damage from this attack.";
            case "RedirectEnemyAttack": return "Redirect this attack to another hero.";
            case "SkipEnemyTurn": return "Skip one enemy's turn if " + item.MinEnemiesRequired + " or more enemies are alive.";
            default: return item.Effect;
        }
    }

    private void Refresh()
    {
        if (inventory == null) return;
        for (int i = 0; i < slotLabels.Count; i++)
        {
            string id = inventory.EquippedAt(i);
            var item = inventory.Catalog.Find(id);
            slotIcons[i].sprite = item?.Icon;
            slotIcons[i].enabled = item?.Icon != null;
            slotLabels[i].text = item == null ? "+" : item.Icon == null ? "1" : "";
        }
        for (int i = 0; i < listCounters.Count && i < inventory.Catalog.All.Count; i++)
        {
            var item = inventory.Catalog.All[i];
            int count = inventory.Owned(item.Id);
            listCounters[i].text = count.ToString();
            listButtons[i].interactable = count > 0;
        }
        if (!string.IsNullOrEmpty(hoveredId)) HoverEnter(hoveredId, hoveredIcon);
    }

    private void OnDisable()
    {
        if (tooltip != null) tooltip.SetActive(false);
        hoveredId = null;
    }

    private void OnDestroy()
    {
        if (subscribed && inventory != null) inventory.Changed -= Refresh;
    }
}

// Runtime hover component: same file, no manual Inspector setup required.
public sealed class QuizItemHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private QuizItemLoadoutUI owner;
    private string itemId;
    private int slot = -1;

    public void Configure(QuizItemLoadoutUI ui, string id)
    {
        owner = ui; itemId = id; slot = -1;
    }

    public void ConfigureSlot(QuizItemLoadoutUI ui, int slotIndex)
    {
        owner = ui; itemId = null; slot = slotIndex;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (owner == null) return;
        string id = slot >= 0 ? owner.ItemAtSlot(slot) : itemId;
        if (!string.IsNullOrEmpty(id)) owner.HoverEnter(id, (RectTransform)transform);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (owner == null) return;
        string id = slot >= 0 ? owner.ItemAtSlot(slot) : itemId;
        if (!string.IsNullOrEmpty(id)) owner.HoverExit(id);
    }
}
