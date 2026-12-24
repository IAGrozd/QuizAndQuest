using System;
using UnityEngine;

// Temporary alive/dead state; replace SetAlive calls with HP logic later.
public class BattleUnit : MonoBehaviour
{
    public enum Side { Hero, Enemy }
    public Side Team { get; private set; }
    public int Slot { get; private set; }
    public bool IsAlive { get; private set; } = true;
    public event Action<BattleUnit> OnDied;
    private bool initialized;
    private Transform parentBeforeDeath;
    public BattleCharacterAnimator Animation { get; private set; }

    public void Initialize(Side side, int slot)
    {
        if (!initialized || Team != side) IsAlive = true;
        initialized = true;
        Team = side;
        Slot = slot;
        Animation = GetComponent<BattleCharacterAnimator>();
        if (Animation == null) Animation = gameObject.AddComponent<BattleCharacterAnimator>();
        if (side == Side.Enemy && TryGetComponent<BossCombat>(out var boss))
        {
            if (boss.style == BossCombat.Style.CursedLibrarian) LibrarianSpells.Install(this);
            if (boss.style == BossCombat.Style.NumberLord) NumberLordSpells.Install(this);
            if (boss.style == BossCombat.Style.MadAlchemist) MadAlchemistSpells.Install(this);
            if (boss.style == BossCombat.Style.MutationKing) MutationKingSpells.Install(this);
            if (boss.style == BossCombat.Style.MadPainter) MadPainterSpells.Install(this);
            if (boss.style == BossCombat.Style.CursedCaptain) CursedCaptainSpells.Install(this);
            if (boss.style == BossCombat.Style.ImmortalEmperor) ImmortalEmperorSpells.Install(this);
            if (boss.style == BossCombat.Style.GravityLord) GravityLordSpells.Install(this);
            if (boss.style == BossCombat.Style.RiddleMaster) RiddleMasterSpells.Install(this);
            if (boss.style == BossCombat.Style.ArenaKing) ArenaKingSpells.Install(this);
        }
        Animation.EnterBattle();
        Animation.SetMotion(IsAlive ? BattleCharacterAnimator.Motion.Idle : BattleCharacterAnimator.Motion.Death);
    }

    public void SetAlive(bool alive)
    {
        if (IsAlive == alive) return;
        IsAlive = alive;

        // A future revive can restore the original hierarchy without moving the body.
        if (alive && parentBeforeDeath != null)
        {
            transform.SetParent(parentBeforeDeath, true);
            parentBeforeDeath = null;
        }

        if (Animation != null)
            Animation.SetMotion(alive ? BattleCharacterAnimator.Motion.Idle : BattleCharacterAnimator.Motion.Death);

        if (!alive)
        {
            // Some OnDied listeners (Undead ritual) can revive immediately.
            OnDied?.Invoke(this);

            // Detach only a hero that REALLY remained dead after all death handlers.
            // Otherwise, the moving stage parent would drag the corpse along the ground.
            if (!IsAlive && Team == Side.Hero && transform.parent != null)
            {
                parentBeforeDeath = transform.parent;
                transform.SetParent(null, true); // Preserve world pose at the place of death.
            }
        }
    }

    [ContextMenu("TEST - Kill Unit")]
    private void TestKill() => SetAlive(false);
}
