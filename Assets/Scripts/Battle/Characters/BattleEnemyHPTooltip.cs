using UnityEngine;
using UnityEngine.UI;

// A non-interactive HP tooltip next to the cursor. Reads the existing outline hover target.
// Does not raycast, change target selection, or modify BattleCombatStats.
[DisallowMultipleComponent]
public class BattleEnemyHPTooltip : MonoBehaviour
{
    [Header("Source")]
    [SerializeField] private BattleEnemyOutlineHighlighter highlighter;

    [Header("Appearance")]
    [SerializeField] private Vector2 cursorOffset = new Vector2(22f, -18f);
    [SerializeField] private Vector2 panelSize = new Vector2(240f, 78f);
    [SerializeField] private Color backgroundColor = new Color(0.055f, 0.075f, 0.09f, 0.93f);
    [SerializeField] private Color healthColor = new Color(0.84f, 0.20f, 0.23f, 1f);
    [SerializeField] private Color healthBackgroundColor = new Color(0.25f, 0.12f, 0.14f, 1f);
    [SerializeField] private int sortingOrder = 150;

    private GameObject canvasObject;
    private RectTransform panel;
    private Text nameText, bossText;
    private Text healthText;
    private RectTransform healthFillRect;
    private bool hasWarnedAboutFont;

    private void Awake()
    {
        if (highlighter == null)
            highlighter = GetComponent<BattleEnemyOutlineHighlighter>();
        if (highlighter == null)
            highlighter = FindFirstObjectByType<BattleEnemyOutlineHighlighter>();

        BuildUI();
        Show(false);
    }

    private void LateUpdate()
    {
        if (highlighter == null || panel == null || BattlePause.BlockInput || BattlePanelFit.ModalVisible)
        {
            Show(false);
            return;
        }

        BattleUnit hovered = highlighter.HoveredEnemy;
        if (hovered == null)
        {
            Show(false);
            return;
        }

        BattleCombatStats stats = hovered.GetComponent<BattleCombatStats>();
        if (stats == null || stats.MaxHp <= 0)
        {
            Show(false);
            return;
        }

        Show(true);
        nameText.text = string.IsNullOrWhiteSpace(stats.ClassName) ? "Enemy" : stats.ClassName;
        var boss = hovered.GetComponent<BossCombat>();
        bool details = boss || stats.Tactics != null;
        bossText.gameObject.SetActive(details);
        if (boss) bossText.text = boss.Tooltip();
        else if (stats.Tactics != null) bossText.text = stats.Tactics.Description;
        Vector2 size = panelSize + (details ? Vector2.up * 62f : Vector2.zero);
        panel.sizeDelta = size;
        healthText.text = stats.Hp + " / " + stats.MaxHp + " HP";
        float hpRatio = Mathf.Clamp01(stats.Hp / (float)stats.MaxHp);
        healthFillRect.anchorMax = new Vector2(hpRatio, 1f);

        Vector2 mouse = Input.mousePosition;
        float x = Mathf.Clamp(mouse.x + cursorOffset.x, 0f, Mathf.Max(0f, Screen.width - panelSize.x));
        float y = Mathf.Clamp(mouse.y + cursorOffset.y - size.y, 0f, Mathf.Max(0f, Screen.height - size.y));
        panel.anchoredPosition = new Vector2(x, y);
    }

    private void BuildUI()
    {
        canvasObject = new GameObject("__EnemyHPTooltipCanvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;

        // No GraphicRaycaster: tooltip cannot intercept pointer events or block enemy hover.
        GameObject panelObject = new GameObject("EnemyHPPanel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(canvasObject.transform, false);
        panel = panelObject.GetComponent<RectTransform>();
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.zero;
        panel.pivot = Vector2.zero;
        panel.sizeDelta = panelSize;
        Image background = panelObject.GetComponent<Image>();
        background.sprite = Resources.Load<Sprite>("EnemyTooltipFrame");
        background.type = Image.Type.Sliced;
        background.pixelsPerUnitMultiplier = 2.5f;
        background.color = background.sprite ? RewardArt.Tint(0x80584a) : backgroundColor;
        background.raycastTarget = false;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null && !hasWarnedAboutFont)
        {
            Debug.LogWarning("BattleEnemyHPTooltip: LegacyRuntime.ttf not found. Assign a compatible built-in font or replace the Text UI with TMP.", this);
            hasWarnedAboutFont = true;
        }

        bossText = CreateText("BossTrait", font, 14, FontStyle.Normal, TextAnchor.MiddleLeft,
            new Vector2(16f, panelSize.y - 10f), new Vector2(panelSize.x - 32f, 62f));
        bossText.color = new Color(1f, .85f, .5f);
        nameText = CreateText("EnemyName", font, 15, FontStyle.Bold, TextAnchor.MiddleLeft,
            new Vector2(16f, 43f), new Vector2(panelSize.x - 32f, 24f));
        nameText.color = RewardArt.Tint(0xffda86);
        healthText = CreateText("HPValue", font, 13, FontStyle.Normal, TextAnchor.MiddleRight,
            new Vector2(16f, 25f), new Vector2(panelSize.x - 32f, 20f));

        GameObject trackObj = CreateImage("HPTrack", healthBackgroundColor,
            new Vector2(16f, 13f), new Vector2(panelSize.x - 32f, 10f), panel);
        GameObject fillObj = CreateImage("HPFill", healthColor,
            Vector2.zero, Vector2.zero, trackObj.GetComponent<RectTransform>());
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        healthFillRect = fillRect;
        // A Simple Image without a sprite renders a solid color.
        // Shrinking the right anchor controls how much HP remains.
        fillObj.GetComponent<Image>().type = Image.Type.Simple;
    }

    private Text CreateText(string objectName, Font font, int size, FontStyle style, TextAnchor alignment,
        Vector2 position, Vector2 dimensions)
    {
        GameObject obj = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(panel, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
        Text label = obj.GetComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = RewardArt.Tint(0xffefd0);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 10;
        label.resizeTextMaxSize = size;
        label.alignment = alignment;
        label.raycastTarget = false;
        label.supportRichText = false;
        return label;
    }

    private static GameObject CreateImage(string objectName, Color color, Vector2 position,
        Vector2 dimensions, RectTransform parent)
    {
        GameObject obj = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return obj;
    }

    private void Show(bool visible)
    {
        if (panel != null && panel.gameObject.activeSelf != visible)
            panel.gameObject.SetActive(visible);
    }

    private void OnDestroy()
    {
        if (canvasObject != null)
            Destroy(canvasObject);
    }
}
