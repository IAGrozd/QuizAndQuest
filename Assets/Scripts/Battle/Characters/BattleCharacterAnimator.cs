using UnityEngine;

// One active boolean at a time, including a separate CounterAttack state.
public class BattleCharacterAnimator : MonoBehaviour
{
    public enum Motion { Idle, Walking, Attack, Ability, Dodge, Hit, Death, Victory, CounterAttack }

    [SerializeField] private Animator animator;
    public Motion Current { get; private set; } = Motion.Idle;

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
