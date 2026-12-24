using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One controller per Battle Scene. Binds the existing Canvas_BattleBanner/Items UI.
// This object has no effect on turn order until a valid charge is explicitly committed.
public sealed class QuizBattleItemController : MonoBehaviour
{
    public enum Phase { None, HeroDecision, Question, EnemyPreparation }
    private sealed class Slot
    {
        public string Id;
        public int Charges; // 1 equipped copy = 1 use for the entire level.
        public bool ConsumedCopy;
        public Button Button;
        public Image Icon;
        public Color IconTint;
        public TextAlignmentOptions CountAlignment;
        public TMP_Text Label;
    }
    private readonly Slot[] slots = new Slot[QuizItemInventory.SlotCount];
    private readonly Dictionary<BattleUnit, float> nextDamage = new Dictionary<BattleUnit, float>();
    private QuizItemInventory inventory;
    private BattleTurnManager turns;
    private BattleQuestionPanel questions;
    private BattleUnit currentHero, currentEnemy, enemyTarget;
    private List<BattleUnit> heroTeam, enemyTeam;
    private Phase phase;
    private float incomingMultiplier = 1f;
    private bool preparingEnemy;
    private int targetingSlot = -1;
    private bool pickingTarget => targetingSlot >= 0;
    private int targetingFrame;
    private bool cancelOnRelease;
    private BattleEnemyOutlineHighlighter highlights;
    private bool alreadyUsedThisPreparation;
    [SerializeField] private Canvas uiCanvas;
    private RectTransform root;
    private RectTransform tray;
    private Button continueButton;
    private RectTransform tooltipRect;
    private GameObject tooltip;
    private TMP_Text tooltipText;
    private Canvas tooltipCanvas;
    private int hoveredSlot = -1;
    [UnityEngine.Serialization.FormerlySerializedAs("tooltipOffsetY")]
    [SerializeField] private float tooltipGap = 20f;
    private bool uiBound;
    public BattleUnit RedirectedTarget { get; private set; }
    public BattleUnit ExtraTurnTarget { get; private set; }
    public bool SkipCurrentEnemy { get; private set; }
    public bool EnemyPreparationComplete => !preparingEnemy;

    private void Awake()
    {
        inventory = QuizItemBootstrap.Ensure();
        ResolveDependencies();
        if (inventory == null) { Debug.LogWarning("Battle items disabled: no GameManager/inventory.", this); return; }
        for (int i = 0; i < slots.Length; i++)
        {
            string id = inventory.EquippedAt(i);
            var def = inventory.Catalog.Find(id);
            slots[i] = new Slot { Id = id, Charges = def == null ? 0 : 1 };
        }
    }
    // The question panel may be inactive at Awake. Reacquire it when the question opens.
    // In Unity 6 this search includes inactive components without requiring Inspector links.
    private void ResolveDependencies()
    {
        if (questions == null) questions = FindFirstObjectByType<BattleQuestionPanel>(FindObjectsInactive.Include);
        if (turns == null) turns = FindFirstObjectByType<BattleTurnManager>(FindObjectsInactive.Include);
    }

    private void Start()
    {
        StartCoroutine(BindBattleBannerWhenReady());
    }

    // Battle banner may be instantiated after this controller's Start.
    // Search inactive objects too, and never generate a replacement Items panel.
    private IEnumerator BindBattleBannerWhenReady()
    {
        for (int attempt = 0; attempt < 300 && !uiBound; attempt++)
        {
            Transform items = FindBattleItems();
            Transform holder = items != null ? FindDeep(items, "ItemHolderBG") : null;
            Transform tool = items != null ? FindDeep(items, "ItemsToolTip") : null;
            if (tool == null && items != null) tool = FindDeep(items, "ItemsTooltip");
            bool slotsReady = holder != null;
            if (slotsReady)
                for (int i = 0; i < slots.Length; i++)
                    if (holder.Find("Item_" + (i + 1)) == null) slotsReady = false;

            if (slotsReady && tool != null && inventory != null)
            {
                root = items as RectTransform;
                if (root == null) { Debug.LogError("Battle Items needs a RectTransform.", this); yield break; }
                uiCanvas = root.GetComponentInParent<Canvas>(true);
                if (uiCanvas == null) { Debug.LogError("Battle Items Canvas missing.", this); yield break; }
                BindTooltip(tool);
                for (int i = 0; i < slots.Length; i++)
                {
                    int selected = i;
                    Transform slotObject = holder.Find("Item_" + (i + 1));
                    Button button = EnsureSlotButton(slotObject);
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => SelectSlot(selected));
                    slots[i].Button = button;
                    slots[i].Icon = slotObject.Find("EquippedIcon").GetComponent<Image>();
                    slots[i].IconTint = slots[i].Icon.color;
                    slots[i].Label = slotObject.Find("BattleItemCount").GetComponent<TMP_Text>();
                    slots[i].CountAlignment = slots[i].Label.alignment;
                    BattleItemHoverRelay hover = slotObject.GetComponent<BattleItemHoverRelay>();
                    if (hover == null) hover = slotObject.gameObject.AddComponent<BattleItemHoverRelay>();
                    hover.Configure(this, i);
                }

                tray = holder as RectTransform;
                continueButton = uiCanvas.transform.Find("Continue").GetComponent<Button>();
                continueButton.onClick.AddListener(() =>
                {
                    if (pickingTarget) FinishTargeting(null);
                    else preparingEnemy = false;
                });
                uiBound = true;
                Refresh();
                Debug.Log("QuizBattleItemController ready: existing Canvas_BattleBanner/Items bound.", this);
                yield break;
            }
            yield return null;
        }
        Debug.LogError("QuizBattleItemController: Could not locate Canvas_BattleBanner/Items/ItemHolderBG (Item_1..4) and ItemsToolTip.", this);
    }

    private static Transform FindDeep(Transform parent, string targetName)
    {
        if (parent == null) return null;
        if (parent.name == targetName) return parent;
        foreach (Transform child in parent)
        {
            Transform found = FindDeep(child, targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindBattleItems()
    {
        // Prefer the explicit Battle Banner to avoid finding the Main Menu Items panel.
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            {
                Transform banner = FindDeep(sceneRoot.transform, "Canvas_BattleBanner");
                if (banner == null) continue;
                Transform items = FindDeep(banner, "Items");
                if (items != null && FindDeep(items, "ItemHolderBG") != null) return items;
            }
        }
        return null;
    }

    private static Button EnsureSlotButton(Transform slot)
    {
        Button btn = slot.GetComponent<Button>();
        if (btn == null) btn = slot.gameObject.AddComponent<Button>();
        Graphic image = slot.GetComponent<Graphic>();
        if (image == null) image = slot.gameObject.AddComponent<Image>();
        image.raycastTarget = true;
        btn.targetGraphic = image;
        return btn;
    }

    private void BindTooltip(Transform tool)
    {
        tooltip = tool.gameObject;
        tooltipRect = tool as RectTransform;
        tooltipCanvas = tool.GetComponentInParent<Canvas>(true);
        Transform textObject = FindDeep(tool, "Text");
        tooltipText = textObject != null ? textObject.GetComponent<TMP_Text>() : null;
        if (tooltipText == null)
            tooltipText = tool.GetComponentInChildren<TMP_Text>(true);
        if (tooltipText == null)
            Debug.LogWarning("ItemsToolTip/Text needs a TextMeshPro text component.", this);
        else
        {
            tooltipText.textWrappingMode = TextWrappingModes.Normal;
        }
        // Prevent the tooltip and text from intercepting pointer enter/exit and clicks.
        foreach (Graphic graphic in tool.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        tooltip.SetActive(false);
    }

    public void OnItemHoverEnter(int index)
    {
        if (pickingTarget || index < 0 || index >= slots.Length || tooltip == null || tooltipText == null) return;
        QuizItemCatalog.Item def = inventory?.Catalog.Find(slots[index].Id);
        if (def == null) return;
        hoveredSlot = index;
        tooltipText.text = QuizItemLoadoutUI.TooltipText(def);
        tooltip.SetActive(true);
        PositionTooltip();
    }

    public void OnItemHoverExit(int index)
    {
        if (hoveredSlot != index) return;
        hoveredSlot = -1;
        if (tooltip != null) tooltip.SetActive(false);
    }

    private void LateUpdate()
    {
        // The question closes before its answer review finishes.
        if (phase == Phase.Question && questions != null && !questions.IsOpen)
            SetPhase(Phase.None, null);
        if (pickingTarget && !BattlePause.BlockInput && Time.frameCount != targetingFrame)
        {
            // Wait for UI release so the same click cannot activate a restored button.
            if (Input.GetMouseButtonDown(0))
            {
                cancelOnRelease = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!cancelOnRelease) PickAt(Input.mousePosition);
            }
            if (cancelOnRelease && Input.GetMouseButtonUp(0)) FinishTargeting(null);
        }
        if (hoveredSlot >= 0 && tooltip != null && tooltip.activeInHierarchy)
            PositionTooltip();
    }

    private void PositionTooltip()
    {
        if (hoveredSlot < 0 || !tooltipCanvas || !tooltipRect) return;
        var canvas = (RectTransform)tooltipCanvas.rootCanvas.transform;
        var slot = (RectTransform)slots[hoveredSlot].Button.transform;
        var point = canvas.InverseTransformPoint(slot.TransformPoint(slot.rect.center));
        var half = tooltipRect.rect.size * .5f * (tooltipRect.lossyScale.x / canvas.lossyScale.x);
        point.x = canvas.InverseTransformPoint(tray.TransformPoint(0, tray.rect.yMin, 0)).x
            - tooltipGap - half.x;
        point.y = Mathf.Clamp(point.y, canvas.rect.yMin + half.y, canvas.rect.yMax - half.y);
        tooltipRect.position = canvas.TransformPoint(point);
    }

    private void ApplyPhaseVisibility(bool anyUsable)
    {
        if (root != null) root.gameObject.SetActive(anyUsable);
        if (continueButton != null) continueButton.gameObject.SetActive(phase == Phase.EnemyPreparation || pickingTarget);
        if (!anyUsable)
        {
            hoveredSlot = -1;
            if (tooltip != null) tooltip.SetActive(false);
        }
    }

    public void SetTeams(List<BattleUnit> heroes, List<BattleUnit> enemies)
    {
        heroTeam = heroes; enemyTeam = enemies;
    }
    public void SetPhase(Phase next, BattleUnit actor)
    {
        if (phase != next && pickingTarget) ClearTargeting();
        phase = next; currentHero = actor;
        Refresh();
    }
    public void BeginQuestion(BattleUnit actor)
    {
        ResolveDependencies();
        SetPhase(Phase.Question, actor);
    }
    public void BeginEnemyPreparation(BattleUnit enemy, BattleUnit intendedTarget)
    {
        ResolveDependencies();
        currentEnemy = enemy; enemyTarget = intendedTarget; RedirectedTarget = null;
        SkipCurrentEnemy = false; incomingMultiplier = 1f;
        if (inventory == null || root == null) { preparingEnemy = false; return; }
        alreadyUsedThisPreparation = false; preparingEnemy = true;
        SetPhase(Phase.EnemyPreparation, null);
    }
    public float ConsumeIncomingMultiplier()
    {
        float value = incomingMultiplier; incomingMultiplier = 1f; return value;
    }
    public float ConsumeNextDamageMultiplier(BattleUnit actor)
    {
        if (actor == null || !nextDamage.TryGetValue(actor, out float value)) return 1f;
        nextDamage.Remove(actor); return value;
    }
    public BattleUnit ConsumeExtraTurn()
    {
        BattleUnit value = ExtraTurnTarget; ExtraTurnTarget = null; return value;
    }
    private bool MatchesTiming(QuizItemCatalog.Item def)
    {
        if (phase == Phase.Question) return def.Timing == "DuringQuestion";
        if (phase == Phase.EnemyPreparation) return def.Timing == "BeforeEnemyAttack";
        if (phase == Phase.HeroDecision) return def.Timing == "BeforeHeroAction" || def.Timing == "OnTurnSelect";
        return false;
    }
    private void Refresh()
    {
        bool anyUsable = false;
        ResolveDependencies();
        for (int i = 0; i < slots.Length; i++)
        {
            Slot slot = slots[i]; if (slot?.Button == null) continue;
            var def = inventory?.Catalog.Find(slot.Id);
            slot.Icon.sprite = def?.Icon;
            slot.Icon.enabled = slot.Icon.sprite != null;
            slot.Label.alignment = slot.Icon.enabled ? slot.CountAlignment : TextAlignmentOptions.Center;
            slot.Label.text = def == null ? "+" : slot.Charges.ToString();
            bool possible = def != null && slot.Charges > 0 && MatchesTiming(def) && !pickingTarget;
            if (possible && phase == Phase.Question)
                possible = questions != null && questions.CanUseHint(def.Effect);
            if (possible && phase == Phase.EnemyPreparation)
                possible = !alreadyUsedThisPreparation &&
                    (def.MinEnemiesRequired == 0 || Alive(enemyTeam) >= def.MinEnemiesRequired) &&
                    (def.Effect != "RedirectEnemyAttack" || Alive(heroTeam) > 1);
            if (possible && def.Effect == "DamageMultiplier")
                possible = currentHero != null && !nextDamage.ContainsKey(currentHero);
            if (possible && def.Effect == "GrantExtraTurn")
                possible = ExtraTurnTarget == null && Alive(heroTeam) > 0;
            if (possible && (def.Effect == "GrantExtraTurn" || def.Effect == "RedirectEnemyAttack" || def.Effect == "SkipEnemyTurn"))
                possible = turns != null && turns.TargetHighlights && (def.Effect != "SkipEnemyTurn" || Alive(enemyTeam) > 0);
            anyUsable |= possible;
            slot.Button.interactable = possible;
            slot.Icon.color = slot.IconTint * (possible ? Color.white :
                slot.Charges > 0 ? new Color(.78f, .78f, .78f, 1f) : new Color(.5f, .5f, .5f, .5f));
        }
        if (phase == Phase.EnemyPreparation && !pickingTarget && !anyUsable)
        {
            preparingEnemy = false;
            phase = Phase.None;
        }
        ApplyPhaseVisibility(anyUsable);
    }
    private static int Alive(List<BattleUnit> team)
    {
        int count = 0;
        if (team != null) foreach (BattleUnit unit in team) if (unit != null && unit.IsAlive) count++;
        return count;
    }
    private void SelectSlot(int slotIndex)
    {
        ResolveDependencies();
        if (pickingTarget || slotIndex < 0 || slotIndex >= slots.Length) return;
        Slot slot = slots[slotIndex]; var def = inventory.Catalog.Find(slot.Id);
        if (def == null || slot.Charges <= 0 || !MatchesTiming(def)) return;
        if (phase == Phase.Question && (questions == null || !questions.CanUseHint(def.Effect))) return;
        if (phase == Phase.EnemyPreparation && (alreadyUsedThisPreparation ||
            (def.MinEnemiesRequired > 0 && Alive(enemyTeam) < def.MinEnemiesRequired))) return;
        if (def.Effect == "GrantExtraTurn" || def.Effect == "RedirectEnemyAttack" || def.Effect == "SkipEnemyTurn")
        {
            List<BattleUnit> candidates = def.Effect == "SkipEnemyTurn" ? enemyTeam : heroTeam;
            if (def.Effect == "RedirectEnemyAttack")
            {
                candidates = new List<BattleUnit>();
                foreach (BattleUnit h in heroTeam) if (h != null && h.IsAlive && h != enemyTarget) candidates.Add(h);
            }
            if (Alive(candidates) == 0 || turns == null || !turns.TargetHighlights) return;
            targetingSlot = slotIndex;
            GameSounds.Play(GameSounds.Bank?.Equip);
            targetingFrame = Time.frameCount;
            highlights = turns.TargetHighlights;
            highlights.BeginItemTargeting(candidates, def.Effect != "SkipEnemyTurn");
            if (phase == Phase.HeroDecision) turns.HeroActions?.SetItemTargeting(true);
            OnItemHoverExit(hoveredSlot);
            Refresh();
            return;
        }
        Commit(slotIndex, def, null);
    }

    private void PickAt(Vector3 position)
    {
        FinishTargeting(highlights ? highlights.UnitAt(position) : null);
    }

    private void ClearTargeting()
    {
        targetingSlot = -1;
        cancelOnRelease = false;
        if (highlights) highlights.EndItemTargeting();
        highlights = null;
        if (phase == Phase.HeroDecision && turns) turns.HeroActions?.SetItemTargeting(false);
    }

    private void FinishTargeting(BattleUnit target)
    {
        if (!pickingTarget) return;
        int index = targetingSlot;
        ClearTargeting();
        var def = inventory.Catalog.Find(slots[index].Id);
        if (target && target.IsAlive && def != null && MatchesTiming(def))
            Commit(index, def, target);
        else if (phase == Phase.EnemyPreparation)
            preparingEnemy = false;
        Refresh();
    }

    private void Commit(int index, QuizItemCatalog.Item def, BattleUnit target)
    {
        Slot slot = slots[index];
        if (slot.Charges < 1) return;
        if (def.Effect == "DamageMultiplier" && (currentHero == null || nextDamage.ContainsKey(currentHero))) return;
        if (def.Effect == "GrantExtraTurn" && (target == null || !target.IsAlive || ExtraTurnTarget != null)) return;
        if (def.Effect == "RedirectEnemyAttack" && (target == null || !target.IsAlive || target == enemyTarget)) return;
        if (def.Effect == "SkipEnemyTurn" && (target == null || !target.IsAlive)) return;
        if (phase == Phase.Question && (questions == null || !questions.CanUseHint(def.Effect))) return;
        if (!slot.ConsumedCopy && !inventory.ConsumeEquippedCopy(index, slot.Id)) return;
        slot.ConsumedCopy = true;
        GameSounds.Play(GameSounds.Bank?.Item);
        slot.Charges = 0; // Every slot is spent on its first successful use.
        if (phase == Phase.Question) { questions.ApplyHint(def.Effect); }
        else if (def.Effect == "DamageMultiplier") nextDamage[currentHero] = def.Value;
        else if (def.Effect == "IncomingDamageMultiplier") incomingMultiplier *= def.Value;
        else if (def.Effect == "RedirectEnemyAttack") RedirectedTarget = target;
        else if (def.Effect == "GrantExtraTurn") ExtraTurnTarget = target;
        else if (def.Effect == "SkipEnemyTurn")
        {
            turns?.BlockEnemyWithItem(target);
            if (target == currentEnemy) SkipCurrentEnemy = true;
        }
        if (phase == Phase.EnemyPreparation)
        {
            alreadyUsedThisPreparation = true;
            if (def.Effect == "RedirectEnemyAttack" || SkipCurrentEnemy)
                preparingEnemy = false;
        }
        Debug.Log($"Item used: {def.Id}, charges left {slot.Charges}.", this);
        Refresh();
        if (hoveredSlot == index) OnItemHoverEnter(index);
    }
    public void Hide() { preparingEnemy = false; SetPhase(Phase.None, null); }
}

// Pointer relay is added to the four pre-existing buttons at runtime.
public sealed class BattleItemHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private QuizBattleItemController owner;
    private int slot;

    public void Configure(QuizBattleItemController controller, int slotIndex)
    {
        owner = controller;
        slot = slotIndex;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (owner != null) owner.OnItemHoverEnter(slot);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (owner != null) owner.OnItemHoverExit(slot);
    }
}
