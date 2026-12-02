using UnityEngine;

// Separate runtime health/stats; BattleUnit remains the source of death events.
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

    public void Configure(string id, string knowledge, string className, int hp, int damage,
        int dodge, int counter, int counterDamage, string defenseReaction)
    {
        DefinitionId = id; Knowledge = knowledge; ClassName = className;
        MaxHp = Mathf.Max(1, hp); Hp = MaxHp; Damage = Mathf.Max(0, damage);
        DodgePercent = Mathf.Clamp(dodge, 0, 100); CounterPercent = Mathf.Clamp(counter, 0, 100);
        CounterDamagePercent = Mathf.Max(0, counterDamage); DefenseReaction = defenseReaction;
    }

    public void TakeDamage(int amount)
    {
        var unit = GetComponent<BattleUnit>();
        if (unit == null || !unit.IsAlive || amount <= 0) return;
        Hp = Mathf.Max(0, Hp - amount);
        Debug.Log($"{name} took {amount} damage (HP {Hp}/{MaxHp})", this);
        if (Hp == 0) unit.SetAlive(false);
    }
}
