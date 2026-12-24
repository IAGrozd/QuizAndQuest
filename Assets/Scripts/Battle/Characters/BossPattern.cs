using System.Collections.Generic;
using UnityEngine;
using Style = BossCombat.Style;

// Per encounter. Both the battle and the balance tests use these rules.
// Target ids are stable for the whole fight, even when a hero dies.
public sealed class BossPattern
{
    readonly Style style;
    public BossPattern(Style style) => this.style = style;
    public int Attacks { get; private set; }
    public int Phase { get; private set; } = 1;
    public int Stacks { get; private set; }
    public bool Solved { get; private set; }
    public bool Exposed { get; private set; }
    public int Cooldown { get; private set; }
    int phaseTurns, previous, repeats, lastAttacker, marked;
    readonly Dictionary<int,int> damageByHero = new();
    public int Cycle => Attacks % 3;
    public int UntilSpecial => style == Style.GravityLord && Phase == 2
        ? 2 - phaseTurns % 2 : 3 - phaseTurns % 3;
    public bool Explodes(int id) => Stacks == 3 && marked == id;
    public bool Execute(float hp) => hp <= 30 && Cooldown == 0;
    public int Contribution(int id) => damageByHero.TryGetValue(id, out int sum) ? sum : 0;

    public int Mitigate(int amount, bool direct)
    {
        if (style == Style.ArenaKing) return Mathf.Max(1, Mathf.RoundToInt(amount * .8f));
        if (style == Style.ImmortalEmperor && Phase == 1) return Mathf.Max(1, Mathf.RoundToInt(amount * .85f));
        if (!direct || !Exposed) return amount;
        Exposed = false;
        return Mathf.RoundToInt(amount * 1.2f);
    }

    public int Damaged(int remaining, int max, int source, int dealt)
    {
        if (source != 0)
        {
            lastAttacker = source;
            damageByHero[source] = Contribution(source) + dealt;
        }
        int next = Phase;
        if (style == Style.GravityLord)
            next = remaining * 100 < max * 33 ? 3 : remaining * 100 < max * 66 ? 2 : 1;
        if ((style == Style.MutationKing || style == Style.ImmortalEmperor) && remaining * 2 <= max)
            next = 2;
        if (next <= Phase) return 0;
        Phase = next;
        if (style == Style.GravityLord) phaseTurns = 0;
        return style == Style.MutationKing ? Mathf.RoundToInt(max * .35f) : 0;
    }

    public float Weight(int id, string role, float hp, bool topPower, bool topHealth, bool topContributor)
    {
        float weight = EnemyTactics.BaseWeight(role);
        if (style == Style.CursedCaptain)
            weight *= hp < 15 ? 2.5f : hp < 30 ? 2f : hp < 50 ? 1.5f : 1;
        else weight *= hp <= 15 ? 1.3f : hp <= 30 ? 1.2f : hp <= 50 ? 1.1f : 1;
        if (id == previous)
            weight *= style == Style.MadAlchemist
                ? (repeats == 1 ? .9f : repeats == 2 ? .8f : .7f)
                : (repeats == 1 ? .6f : repeats == 2 ? .25f : .1f);
        weight *= (style, role) switch {
            (Style.CursedLibrarian,"Mage") => 1.6f, (Style.CursedLibrarian,"Healer") => 1.5f,
            (Style.CursedLibrarian,"Druid") => 1.3f, (Style.ArenaKing,"Tank") => 1.7f,
            (Style.ArenaKing,"Hero") => 1.5f, (Style.ArenaKing,"Undead") => 1.3f,
            (Style.CursedCaptain,"Healer") => 1.3f, (Style.ImmortalEmperor,"Hero") => 1.6f,
            (Style.ImmortalEmperor,"Tank") => 1.4f,
            (Style.MadPainter,"Mage") when Cycle == 0 => 1.5f,
            (Style.MadPainter,"Druid") when Cycle == 0 => 1.4f,
            (Style.MadPainter,"Assassin") when Cycle == 1 => 1.5f,
            (Style.MadPainter,"Hero") when Cycle == 1 => 1.3f,
            (Style.MutationKing,"Undead") => 1.4f, (Style.MutationKing,"Druid") => 1.3f,
            (Style.RiddleMaster,"Mage" or "Druid") => 1.5f, (Style.RiddleMaster,"Assassin") => 1.3f,
            (Style.MadAlchemist,"Healer") => 1.5f, (Style.MadAlchemist,"Tank" or "Undead") => 1.3f,
            (Style.GravityLord,"Tank" or "Hero") when Phase == 1 => 1.5f,
            _ => 1
        };
        return weight * (style switch {
            Style.ImmortalEmperor when topContributor => 1.5f,
            Style.MutationKing => (id == lastAttacker ? 1.8f : 1f) * (Phase == 2 && hp < 50 ? 1.5f : 1f),
            Style.NumberLord when Cycle == 1 && topPower => 1.8f,
            Style.NumberLord when Cycle == 2 && topHealth => 2f,
            Style.RiddleMaster when marked == id => 1.4f,
            Style.MadAlchemist when marked == id && Stacks > 0 => 3f,
            Style.GravityLord when Phase == 2 && topPower => 1.8f,
            Style.GravityLord when Phase == 3 && topHealth => 2f,
            _ => 1f
        });
    }

    public readonly struct Hit
    {
        public readonly int Primary, Others;
        public readonly string Label;
        public readonly bool HalfArmor, Drain;
        public Hit(int primary, string label = null, int others = 0, bool halfArmor = false, bool drain = false)
        {
            Primary = primary; Others = others; Label = label; HalfArmor = halfArmor; Drain = drain;
        }
    }

    public Hit Strike(int damage, int id, float hp, bool defended, int living)
    {
        int step = Cycle;
        bool special = UntilSpecial == 1;
        repeats = previous == id ? repeats + 1 : 1;
        previous = id;
        Attacks++;
        phaseTurns++;
        // Round positive half-points up (e.g. Execution 23 x 150% = 35).
        int Scale(int percent) => (damage * percent + 50) / 100;
        switch (style)
        {
            case Style.CursedLibrarian:
                if (special) return new Hit(Scale(125), "LIFE DRAIN", drain:true);
                break;
            case Style.ArenaKing:
                if (special) return new Hit(Scale(150), "GROUND SLAM", halfArmor:true);
                break;
            case Style.CursedCaptain:
                if (Execute(hp)) { Cooldown = 2; return new Hit(Scale(150), "EXECUTION"); }
                if (Cooldown > 0) Cooldown--;
                if (hp < 50) return new Hit(Scale(115), "BLOOD IN THE WATER");
                break;
            case Style.ImmortalEmperor:
                if (Phase == 2) damage = Scale(125);
                if (special) return new Hit(Scale(140), "IMPERIAL STRIKE");
                break;
            case Style.MadPainter:
                if (step == 1) return new Hit(Scale(140), "BRUSH SLASH");
                if (step == 2) return new Hit(Scale(living == 1 ? 125 : 60), "COLOR EXPLOSION", Scale(60));
                break;
            case Style.MutationKing:
                if (Phase == 2) damage = Scale(120);
                if (special) return new Hit(Scale(130), "SAVAGE MUTATION");
                break;
            case Style.NumberLord:
                if (step == 0) return new Hit(Scale(75));
                if (step == 2) return new Hit(Scale(175), "SEQUENCE");
                break;
            case Style.RiddleMaster:
                int power = Scale(Solved ? 50 : 100 + 10 * Stacks);
                Solved = defended;
                if (defended) Exposed = true;
                marked = defended ? 0 : id;
                Stacks = defended ? 0 : Mathf.Min(3, Stacks + 1);
                return new Hit(power, defended ? "RIDDLE SOLVED" : "CURSE x" + Stacks);
            case Style.MadAlchemist:
                if (marked != id || defended) Stacks = 0;
                marked = id;
                int acid = Scale(100 + 15 * Stacks);
                if (Stacks == 3) { Stacks = 0; return new Hit(acid, "CHEMICAL EXPLOSION", 10); }
                if (!defended) Stacks++;
                return new Hit(acid, defended ? "CLEANSED" : "ACID x" + Stacks);
            case Style.GravityLord:
                if (Phase == 3 && special)
                {
                    int hole = living == 1 ? 43 : living == 2 ? 28 : 22;
                    return new Hit(hole, "BLACK HOLE", hole);
                }
                damage = Scale(Phase == 1 ? 100 : Phase == 2 ? 110 : 120);
                if (special) return new Hit(damage, "GRAVITY WAVE", Phase == 1 ? 10 : 12);
                break;
        }
        return new Hit(damage);
    }
}
