using UnityEngine;

// Runtime combat data. Hero HP is preserved between stages by BattleTurnManager.
public class BattleCombatStats : MonoBehaviour
{
    public string DefinitionId { get; private set; }
    public string Knowledge { get; private set; }
    public string ClassName { get; private set; }
    public int MaxHp { get; private set; }
    public int Hp { get; private set; }
    public int Damage { get; private set; }
    public int DodgePercent { get; private set; }
    public int CounterPercent { get; private set; }
    public int CounterDamagePercent { get; private set; }
    public string DefenseReaction { get; private set; }

    // Heroes: XML Defense.DamageTakenPercent; relevant only after successful QTE + question.
    public int DefenseDamageTakenPercent { get; private set; } = 100;

    // Enemies: XML TargetingAI and EnragedPhase.
    public int LowHpThresholdPercent { get; private set; } = 30;
    public int LowHpTargetChancePercent { get; private set; } = 70;
    public string PreferredTargetClasses { get; private set; } = "";
    public int PreferredClassChancePercent { get; private set; }
    public bool CanEnrage { get; private set; }
    public int EnrageThresholdPercent { get; private set; } = 25;
    public int EnrageDamageBonusPercent { get; private set; } = 20;
    public int EnrageDefenseReductionPercent { get; private set; }

    public float HpPercent => MaxHp <= 0 ? 0f : 100f * Hp / MaxHp;
    public bool IsEnraged => CanEnrage && Hp > 0 && HpPercent < EnrageThresholdPercent;
    public int EffectiveDamage => IsEnraged
        ? Mathf.RoundToInt(Damage * (1f + EnrageDamageBonusPercent / 100f)) : Damage;
    public int EffectiveDodgePercent => IsEnraged
        ? Mathf.RoundToInt(DodgePercent * (1f - EnrageDefenseReductionPercent / 100f)) : DodgePercent;
    public int EffectiveCounterPercent => IsEnraged
        ? Mathf.RoundToInt(CounterPercent * (1f - EnrageDefenseReductionPercent / 100f)) : CounterPercent;

    public void Configure(string id, string knowledge, string className, int hp, int damage,
        int dodge, int counter, int counterDamage, string defenseReaction)
    {
        DefinitionId = id; Knowledge = knowledge; ClassName = className;
        MaxHp = Mathf.Max(1, hp); Hp = MaxHp; Damage = Mathf.Max(0, damage);
        DodgePercent = Mathf.Clamp(dodge, 0, 100);
        CounterPercent = Mathf.Clamp(counter, 0, 100);
        CounterDamagePercent = Mathf.Max(0, counterDamage);
        DefenseReaction = defenseReaction;
    }

    public void SetHeroDefense(int damageTakenPercent)
    {
        DefenseDamageTakenPercent = Mathf.Clamp(damageTakenPercent, 0, 100);
    }

    public void SetEnemyBehavior(int threshold, int lowChance, string preferredClasses,
        int preferredChance, bool enrage, int enrageThreshold, int damageBonus, int defenseReduction)
    {
        LowHpThresholdPercent = Mathf.Clamp(threshold, 0, 100);
        LowHpTargetChancePercent = Mathf.Clamp(lowChance, 0, 100);
        PreferredTargetClasses = preferredClasses ?? "";
        PreferredClassChancePercent = Mathf.Clamp(preferredChance, 0, 100);
        CanEnrage = enrage;
        EnrageThresholdPercent = Mathf.Clamp(enrageThreshold, 0, 100);
        EnrageDamageBonusPercent = Mathf.Max(0, damageBonus);
        EnrageDefenseReductionPercent = Mathf.Clamp(defenseReduction, 0, 100);
    }

    public void TakeDamage(int amount)
    {
        var unit = GetComponent<BattleUnit>();
        if (unit == null || !unit.IsAlive || amount <= 0) return;
        bool wasEnraged = IsEnraged;
        Hp = Mathf.Max(0, Hp - amount);
        Debug.Log($"{name} took {amount} damage (HP {Hp}/{MaxHp})", this);
        if (Hp == 0) unit.SetAlive(false);
        else if (!wasEnraged && IsEnraged)
            Debug.Log($"{name} entered ENRAGED PHASE (+{EnrageDamageBonusPercent}% damage, -{EnrageDefenseReductionPercent}% defense).", this);
    }
}
