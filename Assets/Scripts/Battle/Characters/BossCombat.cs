using System.Collections.Generic;
using UnityEngine;

// One instance per spawned boss. Only committed attacks advance the pattern.
[DisallowMultipleComponent]
public sealed class BossCombat : MonoBehaviour
{
    public enum Style { CursedLibrarian, ArenaKing, CursedCaptain, ImmortalEmperor,
        MadPainter, MutationKing, NumberLord, RiddleMaster, MadAlchemist, GravityLord }
    public Style style;
    public string knowledge;
    [Header("Base stats when no level XML entry exists")]
    [Min(1)] public int health = 240;
    [Min(1)] public int damage = 30;
    public Color spellColor = Color.magenta;
    [TextArea] public string description;
    BossPattern pattern;
    public BossPattern Pattern => pattern ??= new BossPattern(style);
    public int Attacks => Pattern.Attacks;
    public bool Regenerated => style == Style.MutationKing && Pattern.Phase == 2;
    public bool Ranged => style is Style.CursedLibrarian or Style.NumberLord or Style.RiddleMaster
        or Style.MadAlchemist or Style.GravityLord || (style == Style.MadPainter && Pattern.Cycle != 1);

    public void ConfigureFallback(BattleCombatStats stats)
    {
        int dodge = style switch {
            Style.ArenaKing or Style.MutationKing => 0, Style.MadPainter => 15,
            Style.CursedCaptain or Style.RiddleMaster => 10, _ => 5
        };
        int counter = style switch {
            Style.CursedLibrarian or Style.MadPainter => 5,
            Style.ArenaKing or Style.ImmortalEmperor => 15, _ => 10
        };
        int power = style is Style.ArenaKing or Style.ImmortalEmperor or Style.MutationKing or Style.GravityLord ? 60 : 50;
        stats.Configure("Boss_" + style, knowledge, "Boss", health, damage, dodge, counter, power, "");
    }

    void Signal(string text) => GetComponent<BattleCombatFeedback>()?.ShowBossEffect(text);

    public int Damaged(int remaining, int max, BattleUnit source, int dealt)
    {
        int phase = Pattern.Phase;
        int heal = Pattern.Damaged(remaining, max, source ? source.Slot + 1 : 0, dealt);
        if (phase != Pattern.Phase && (remaining > 0 || heal > 0))
            Signal(style == Style.MutationKing ? "MUTATION" : style == Style.ImmortalEmperor
                ? "LAST STAND" : Pattern.Phase == 2 ? "COLLAPSE" : "BLACK HOLE PHASE");
        return heal;
    }

    public BattleUnit PickTarget(List<BattleUnit> living)
    {
        if (living.Count == 1) return living[0];
        int power = 0, healthMax = 0, contribution = 0;
        foreach (var hero in living)
        {
            var stats = hero.GetComponent<BattleCombatStats>();
            power = Mathf.Max(power, stats.Damage);
            healthMax = Mathf.Max(healthMax, stats.Hp);
            contribution = Mathf.Max(contribution, Pattern.Contribution(hero.Slot + 1));
        }
        float total = 0;
        var weights = new float[living.Count];
        for (int i = 0; i < living.Count; i++)
        {
            int id = living[i].Slot + 1;
            var stats = living[i].GetComponent<BattleCombatStats>();
            weights[i] = Pattern.Weight(id, stats.ActiveClass, stats.HpPercent, stats.Damage == power,
                stats.Hp == healthMax, contribution > 0 && Pattern.Contribution(id) == contribution);
            total += weights[i];
        }
        float roll = Random.value * total;
        for (int i = 0; i < living.Count; i++)
            if ((roll -= weights[i]) < 0) return living[i];
        return living[living.Count - 1];
    }

    public bool Special(BattleCombatStats target) => style switch {
        Style.CursedCaptain => target && Pattern.Execute(target.HpPercent),
        Style.MadPainter => Pattern.Cycle != 0,
        Style.MadAlchemist => target && Pattern.Explodes(target.GetComponent<BattleUnit>().Slot + 1),
        Style.RiddleMaster => Pattern.Solved,
        _ => Pattern.UntilSpecial == 1
    };

    public BossPattern.Hit Strike(BattleUnit target, bool defended, int living)
    {
        var hit = Pattern.Strike(GetComponent<BattleCombatStats>().Damage, target.Slot + 1,
            target.GetComponent<BattleCombatStats>().HpPercent, defended, living);
        if (hit.Label != null) Signal(hit.Label);
        return hit;
    }

    public string Tooltip()
    {
        string next = style switch {
            Style.CursedCaptain => Pattern.Cooldown == 0 ? "Execution ready against low-HP heroes" : $"Attacks before Execution is ready: {Pattern.Cooldown}",
            Style.MadPainter => "Next attack: " + (Pattern.Cycle == 0 ? "Bolt" : Pattern.Cycle == 1 ? "Brush Slash" : "Color Explosion"),
            Style.MadAlchemist => $"Acid stacks: {Pattern.Stacks}/3",
            Style.RiddleMaster => (Pattern.Solved ? "Next spell: half damage" : $"Curse bonus: +{10 * Pattern.Stacks}%") + (Pattern.Exposed ? "\nYour next direct hit: +20%" : ""),
            Style.NumberLord => $"Next attack: {Pattern.Cycle + 1} of 3",
            Style.GravityLord => Pattern.Phase == 3 ? "Black Hole" : "Gravity Wave",
            Style.ImmortalEmperor => "Imperial Strike",
            Style.MutationKing => "Savage Mutation",
            Style.CursedLibrarian => "Life Drain",
            Style.ArenaKing => "Ground Slam",
            _ => ""
        };
        if (style is Style.GravityLord or Style.ImmortalEmperor or Style.MutationKing
            or Style.CursedLibrarian or Style.ArenaKing)
            return description + "\n\n" + next + " — " + EnemyTactics.AttackTiming(Pattern.UntilSpecial);
        return description + "\n\n<b>" + next + "</b>";
    }
}
