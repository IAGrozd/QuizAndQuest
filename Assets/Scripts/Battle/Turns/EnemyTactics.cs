using System.Collections.Generic;
using UnityEngine;

// One instance per ordinary enemy. Only a committed strike advances its pattern.
public sealed class EnemyTactics
{
    public enum Move { Normal, Ambush, CrushingBlow, LastStand, Explosion, Heal, Deception }
    readonly BattleCombatStats stats;
    int attacks, heals, cooldown;
    bool lastStandReady, lastStandUsed;
    public BattleUnit LastAttacker { get; set; }
    public string Class => stats.ClassName;
    public EnemyTactics(BattleCombatStats owner) => stats = owner;

    public void OnDamaged()
    {
        if (Class == "Berserker" && !lastStandUsed && stats.HpPercent <= 25)
            lastStandReady = true;
    }

    public BattleCombatStats HealTarget(IReadOnlyList<BattleUnit> allies)
    {
        if (Class != "Shaman" || heals >= 2 || cooldown > 0) return null;
        BattleCombatStats choice = null;
        foreach (var ally in allies)
        {
            if (!ally || !ally.IsAlive || !ally.TryGetComponent<BattleCombatStats>(out var s) ||
                s == stats || s.ClassName == "Shaman" || s.HpPercent > 50) continue;
            if (!choice || s.HpPercent < choice.HpPercent) choice = s;
        }
        return choice;
    }

    public bool TryHeal(IReadOnlyList<BattleUnit> allies)
    {
        var target = HealTarget(allies);
        if (!target) return false;
        target.Heal(Mathf.RoundToInt(target.MaxHp * .25f));
        heals++;
        cooldown = 2;
        return true;
    }

    public Move Next(IReadOnlyList<BattleUnit> allies)
    {
        if (lastStandReady) return Move.LastStand;
        if (HealTarget(allies)) return Move.Heal;
        if (attacks % 3 != 2) return Move.Normal;
        return Class switch {
            "Bandit" => Move.Ambush, "Brute" => Move.CrushingBlow,
            "Sorcerer" => Move.Explosion, "Trickster" => Move.Deception, _ => Move.Normal
        };
    }

    public float Rage => stats.HpPercent <= 25 ? 1.35f : stats.HpPercent <= 50 ? 1.2f :
        stats.HpPercent <= 75 ? 1.1f : 1f;

    public float Strike(Move move, float targetHP, int living)
    {
        attacks++;
        if (cooldown > 0) cooldown--;
        switch (move)
        {
            case Move.Ambush: return 1.5f;
            case Move.CrushingBlow: return 1.6f;
            case Move.LastStand: lastStandUsed = true; lastStandReady = false; return 1.75f;
            case Move.Explosion: return living == 1 ? 1.25f : living == 2 ? .8f : .6f;
            case Move.Deception: return 1.25f;
        }
        if (Class == "Berserker") return Rage;
        return Class == "Bandit" && targetHP < 40 ? 1.25f : 1f;
    }

    public string Description => Class switch {
        "Bandit" => "+25% damage below 40% target HP. Every third hit: Ambush (150%).",
        "Brute" => "15% armor. Every third hit deals 160% and halves Tank armor.",
        "Berserker" => "Rage increases damage as HP falls. Last Stand: one 175% hit at 25% HP.",
        "Sorcerer" => "Halves Tank armor. Every third attack hits the whole party.",
        "Shaman" => $"Heals a wounded non-Shaman for 25% HP. Uses left: {2-heals}. Cooldown: {cooldown}.",
        "Trickster" => "Dodges 75% of damage. Every third hit: 125% damage and drains 10 mana if undefended.",
        _ => ""
    };

    public static float BaseWeight(string hero) => hero switch {
            "Tank" => 1.6f, "Hero" => 1.15f, "Undead" => 1.1f, "Assassin" => .9f,
            "Mage" => .85f, "Healer" => .8f, _ => 1f
        };
    public static float Weight(string role, string hero, float hp, int repeats, bool retaliating)
    {
        float weight = BaseWeight(hero);
        weight *= (role, hero) switch {
            ("Bandit","Healer") => 1.6f, ("Bandit","Mage") => 1.5f,
            ("Bandit","Assassin") => 1.2f, ("Bandit","Tank") => .8f,
            ("Brute","Tank") => 1.7f, ("Brute","Hero") => 1.4f, ("Brute","Undead") => 1.25f,
            ("Sorcerer","Mage") => 1.5f, ("Sorcerer","Druid") => 1.4f, ("Sorcerer","Healer") => 1.3f,
            ("Shaman","Healer") => 1.6f, ("Shaman","Undead") => 1.4f, ("Shaman","Druid") => 1.25f,
            ("Trickster","Assassin") => 1.5f, ("Trickster","Mage") => 1.4f, ("Trickster","Druid") => 1.3f,
            _ => 1f
        };
        if (role == "Berserker")
            weight *= (hp < 25 ? 1.6f : hp < 50 ? 1.3f : 1f) * (retaliating ? 1.4f : 1f);
        else weight *= hp <= 15 ? 1.5f : hp <= 30 ? 1.3f : hp <= 50 ? 1.15f : 1f;
        return weight * (repeats >= 3 ? .15f : repeats == 2 ? .3f : repeats == 1 ? .65f : 1f);
    }
}
