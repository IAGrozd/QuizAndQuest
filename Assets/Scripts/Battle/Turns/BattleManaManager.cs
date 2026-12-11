using System;
using System.Collections.Generic;
using UnityEngine;

// One shared mana pool for the entire hero party (not per hero).
// Intended to live on a Battle Scene object and persist across stages in that scene.
public class BattleManaManager : MonoBehaviour
{
    [Header("Shared Mana")]
    [SerializeField, Min(1)] private int baseMaxMana = 100;
    [SerializeField, Range(0, 100)] private int startManaPercent = 100;
    [SerializeField, Range(0, 100)] private int sameKnowledgeBonusPercent = 20;

    private bool partyConfigured;
    private bool manaModified;

    public int CurrentMana { get; private set; }
    public int MaxMana { get; private set; }
    public bool IsInitialized { get; private set; }
    public float FillAmount => MaxMana > 0 ? (float)CurrentMana / MaxMana : 0f;
    public event Action<int, int> OnManaChanged;

    private void Awake() => InitializeStartingMana();

    // Unity renders the approach to the first stage before OnBattleStarted fires.
    // Configure the full party pool from the Main Menu selection in Start, so the
    // first visible mana value already includes Knowledge Synergy.
    private void Start() => InitializeFromSelectedHeroes();

    private void InitializeFromSelectedHeroes()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null) return;

        string knowledge = null;
        int count = 0;
        bool synergy = true;
        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot slot = manager.GetSelectedHero(i);
            if (slot == null || slot.Prefab == null || string.IsNullOrWhiteSpace(slot.HeroId))
            {
                synergy = false;
                break;
            }
            string current = SelectedKnowledge(manager, slot.HeroId);
            if (string.IsNullOrWhiteSpace(current))
            {
                synergy = false;
                break;
            }
            if (knowledge == null) knowledge = current;
            else if (!string.Equals(knowledge, current, StringComparison.OrdinalIgnoreCase))
            {
                synergy = false;
                break;
            }
            count++;
        }

        int newMax = Mathf.Max(1, Mathf.RoundToInt(baseMaxMana *
            (synergy && count == 3 ? 1f + sameKnowledgeBonusPercent / 100f : 1f)));
        MaxMana = newMax;
        CurrentMana = Mathf.Clamp(Mathf.RoundToInt(newMax * startManaPercent / 100f), 0, newMax);
        partyConfigured = false;  // Stage registration can still apply the definitive live-hero result.
        IsInitialized = true;
        NotifyChanged();
    }

    private static string SelectedKnowledge(GameManager manager, string heroId)
    {
        heroId = heroId.Trim();
        // Prefer authoritative XML definitions when StreamingAssets has the 70-hero catalog.
        if (manager.Data != null && manager.Data.Heroes != null &&
            manager.Data.Heroes.TryGetValue(heroId, out HeroDefinition definition) &&
            !string.IsNullOrWhiteSpace(definition.Knowledge))
            return definition.Knowledge.Trim();

        // The selection ID carries the knowledge area in the 70-hero naming scheme.
        // Support both current short names and historical XML IDs.
        if (heroId.StartsWith("Hero_Logic_", StringComparison.OrdinalIgnoreCase) ||
            heroId.StartsWith("Hero_LogicCriticalThinking_", StringComparison.OrdinalIgnoreCase)) return "Logic";
        if (heroId.StartsWith("Hero_ArtCulture_", StringComparison.OrdinalIgnoreCase) ||
            heroId.StartsWith("Hero_Art_", StringComparison.OrdinalIgnoreCase)) return "Art & Culture";
        string[] names = { "Mathematics", "History", "Geography", "Physics", "Sport", "Biology", "Chemistry" };
        foreach (string name in names)
            if (heroId.StartsWith("Hero_" + name + "_", StringComparison.OrdinalIgnoreCase)) return name;
        if (heroId.Equals("Hero_Knight", StringComparison.OrdinalIgnoreCase) ||
            heroId.Equals("Hero_Hero", StringComparison.OrdinalIgnoreCase) ||
            heroId.Equals("Hero_Tank", StringComparison.OrdinalIgnoreCase) ||
            heroId.Equals("Hero_Mage", StringComparison.OrdinalIgnoreCase) ||
            heroId.Equals("Hero_Assassin", StringComparison.OrdinalIgnoreCase) ||
            heroId.Equals("Hero_Healer", StringComparison.OrdinalIgnoreCase) ||
            heroId.Equals("Hero_Undead", StringComparison.OrdinalIgnoreCase) ||
            heroId.Equals("Hero_Druid", StringComparison.OrdinalIgnoreCase) ||
            heroId.StartsWith("Hero_English_", StringComparison.OrdinalIgnoreCase)) return "English";
        return null;
    }

    // Show starting mana before entering the first battle.
    private void InitializeStartingMana()
    {
        MaxMana = Mathf.Max(1, baseMaxMana);
        CurrentMana = Mathf.Clamp(Mathf.RoundToInt(MaxMana * startManaPercent / 100f), 0, MaxMana);
        IsInitialized = true;
        partyConfigured = false;
        manaModified = false;
        NotifyChanged();
    }

    // Called after BattleTurnManager has registered and configured the heroes.
    // Calling again for the next stage updates the maximum but preserves current mana.
    public void InitializeForParty(IEnumerable<BattleUnit> party)
    {
        bool synergy = HasSameKnowledgeSynergy(party);
        int newMax = Mathf.Max(1, Mathf.RoundToInt(baseMaxMana *
            (synergy ? 1f + sameKnowledgeBonusPercent / 100f : 1f)));

        // First party configuration: apply synergy to the starting amount too.
        // Every subsequent stage keeps the actual mana already remaining.
        if (!partyConfigured && !manaModified)
        {
            MaxMana = newMax;
            CurrentMana = Mathf.Clamp(Mathf.RoundToInt(MaxMana * startManaPercent / 100f), 0, MaxMana);
        }
        else
        {
            MaxMana = newMax;
            CurrentMana = Mathf.Clamp(CurrentMana, 0, MaxMana);
        }
        partyConfigured = true;
        IsInitialized = true;
        NotifyChanged();
    }

    public bool CanSpendMana(int amount) =>
        IsInitialized && amount >= 0 && CurrentMana >= amount;

    public bool SpendMana(int amount)
    {
        if (!CanSpendMana(amount)) return false;
        if (amount > 0) { CurrentMana -= amount; manaModified = true; NotifyChanged(); }
        return true;
    }

    // No passive regeneration. Call ONLY from approved abilities / items.
    public int RestoreMana(int amount)
    {
        if (!IsInitialized || amount <= 0) return 0;
        int old = CurrentMana;
        CurrentMana = Mathf.Min(MaxMana, CurrentMana + amount);
        if (CurrentMana != old) { manaModified = true; NotifyChanged(); }
        return CurrentMana - old;
    }

    // For starting a completely NEW level using this same Battle Scene instance.
    public void ResetForNewLevel()
    {
        InitializeStartingMana();
        InitializeFromSelectedHeroes();
    }

    private bool HasSameKnowledgeSynergy(IEnumerable<BattleUnit> party)
    {
        if (party == null) return false;
        int count = 0;
        string knowledge = null;
        foreach (BattleUnit unit in party)
        {
            // The synergy needs exactly three living heroes in the active party.
            // A defeated hero cannot keep the bonus active.
            if (unit == null || !unit.IsAlive) return false;
            BattleCombatStats stats = unit.GetComponent<BattleCombatStats>();
            if (stats == null || string.IsNullOrWhiteSpace(stats.Knowledge)) return false;
            string current = stats.Knowledge.Trim();
            if (count == 0) knowledge = current;
            else if (!string.Equals(knowledge, current, StringComparison.OrdinalIgnoreCase)) return false;
            count++;
        }
        return count == 3;
    }

    private void NotifyChanged() => OnManaChanged?.Invoke(CurrentMana, MaxMana);
}
