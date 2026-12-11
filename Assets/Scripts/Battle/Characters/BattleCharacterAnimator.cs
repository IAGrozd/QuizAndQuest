using UnityEngine;

// One active boolean at a time, including a separate CounterAttack state.
public class BattleCharacterAnimator : MonoBehaviour
{
    public enum Motion { Idle, Walking, Attack, Ability, Dodge, Hit, Death, Victory, CounterAttack }

    [SerializeField] private Animator animator;
    public Motion Current { get; private set; } = Motion.Idle;

    public Animator CurrentAnimator => animator;

    // Called only when Druid switches its visible rig. Keeps the same BattleCharacterAnimator.
    public void UseAnimator(Animator nextAnimator)
    {
        if (nextAnimator == null) return;
        animator = nextAnimator;
        SetMotion(Current);
    }

    private static readonly string[] Names =
        { "Idle", "Walking", "Attack", "Ability", "Dodge", "Hit", "Death", "Victory", "CounterAttack" };

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        SetMotion(Motion.Idle);
    }

    public void SetMotion(Motion motion)
    {
        Current = motion;
        if (animator == null || animator.runtimeAnimatorController == null) return;

        foreach (string name in Names)
        {
            bool exists = false;
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == name && p.type == AnimatorControllerParameterType.Bool)
                { exists = true; break; }
            if (exists) animator.SetBool(name, name == Names[(int)motion]);
        }
    }
}
