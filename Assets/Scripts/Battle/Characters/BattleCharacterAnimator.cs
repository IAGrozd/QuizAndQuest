using UnityEngine;

// One active boolean at a time, including a separate CounterAttack state.
public class BattleCharacterAnimator : MonoBehaviour
{
    public enum Motion { Idle, Walking, Attack, Ability, Dodge, Hit, Death, Victory, CounterAttack }

    [SerializeField] private Animator animator;
    public Motion Current { get; private set; } = Motion.Idle;

    public Animator CurrentAnimator => animator;
    private bool inBattle;
    private BattleWeaponGrip grip;
    private bool pacingRun;
    private float previousSpeed;

    // The run clips cover about four leg lengths per second at full speed.
    // Work in world units so small and large avatars keep the same travel time.
    public void MatchRunSpeed(float worldSpeed)
    {
        if (Current!=Motion.Walking || !animator || !animator.isInitialized || !animator.isHuman) return;
        if (TryGetComponent<SampledBossSpells>(out var spells) &&
            (spells.MotionSpeed>0 || spells is ImmortalEmperorSpells)) return;
        var thigh=animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        var knee=animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        var ankle=animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        if (!thigh || !knee || !ankle) return;
        float length=Vector3.Distance(thigh.position,knee.position)+Vector3.Distance(knee.position,ankle.position);
        if (length<.001f) return;
        if (!pacingRun) previousSpeed=animator.speed;
        pacingRun=true;
        float rate = spells ? SampledBossSpells.WalkRate : 1f;
        animator.speed=Mathf.Clamp(worldSpeed/(4.05f*length),.45f*rate,1.65f*rate);
    }

    private void EndRun()
    {
        if (pacingRun && animator) animator.speed=previousSpeed;
        pacingRun=false;
    }

    public void EnterBattle()
    {
        inBattle = true;
        if (!animator) animator = GetComponentInChildren<Animator>(true);
        if (!animator || !animator.runtimeAnimatorController) return;
        var source = animator.runtimeAnimatorController;
        var combat = Resources.Load<AnimatorOverrideController>("BattleIdle/" + source.name);
        if (!combat || (combat != source && combat.runtimeAnimatorController != source)) return;
        if (source != combat) animator.runtimeAnimatorController = combat;
        grip = new BattleWeaponGrip(animator);
    }

    // Measure the visible skin. The same Humanoid clip puts different boots,
    // armour and shoulders at different heights. Cache repeated gait phases
    // per avatar so long map traversals don't keep skinning the same poses.
    private Mesh contactMesh;
    private readonly System.Collections.Generic.List<Vector3> contactVertices = new();
    private SkinnedMeshRenderer skin;
    private Transform hips;
    private float lift;
    private bool settled;
    private readonly float?[] runLift = new float?[60];
    private readonly float?[] idleLift = new float?[48];
    private readonly Vector2?[] mageSoles = new Vector2?[96];
    private Transform leftBoot, rightBoot;
    private Vector3 leftRest, rightRest;

    // Undo the previous adjustment before the Animator evaluates its next pose.
    private void Update()
    {
        if (leftBoot && rightBoot)
        {
            leftBoot.localPosition = leftRest;
            rightBoot.localPosition = rightRest;
            leftBoot = rightBoot = null;
        }
    }

    private void PlantMageBoots(AnimatorStateInfo state)
    {
        leftBoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightBoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (!leftBoot || !rightBoot) return;
        leftRest = leftBoot.localPosition;
        rightRest = rightBoot.localPosition;
        int phase = Mathf.RoundToInt(Mathf.Repeat(state.normalizedTime, 1f) * mageSoles.Length) % mageSoles.Length;
        float size = Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.y));
        if (!mageSoles[phase].HasValue)
        {
            if (!contactMesh) contactMesh = new Mesh { name = "Battle pose contact" };
            skin.BakeMesh(contactMesh);
            contactMesh.GetVertices(contactVertices);
            var rotation = Quaternion.Inverse(skin.transform.rotation);
            var origin = skin.transform.position;
            var left = rotation * (leftBoot.position - origin);
            var right = rotation * (rightBoot.position - origin);
            var up = rotation * Vector3.up;
            var midpoint = (left + right) * .5f;
            var across = Vector3.ProjectOnPlane(right - left, up);
            var soles = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            foreach (var vertex in contactVertices)
            {
                int side = Vector3.Dot(vertex - midpoint, across) < 0 ? 0 : 1;
                float height = (origin.y - transform.position.y + Vector3.Dot(vertex, up)) / size;
                soles[side] = Mathf.Min(soles[side], height);
            }
            mageSoles[phase] = soles;
        }
        var offsets = mageSoles[phase].Value;
        float bottom = Mathf.Min(offsets.x, offsets.y);
        hips.position -= Vector3.up * (size * Mathf.Clamp(bottom + .003f, -.24f, .08f));
        leftBoot.position -= Vector3.up * (size * Mathf.Min(offsets.x - bottom, .08f));
        rightBoot.position -= Vector3.up * (size * Mathf.Min(offsets.y - bottom, .08f));
    }

    private void GroundPose()
    {
        if (!inBattle || !animator.isInitialized || !animator.isHuman) return;
        if (TryGetComponent<SampledBossSpells>(out var boss) && !boss.ShowingAnimator) return;
        if (!skin || !hips)
        {
            skin=animator.GetComponentInChildren<SkinnedMeshRenderer>();
            hips=animator.GetBoneTransform(HumanBodyBones.Hips);
        }
        if (!skin || !skin.enabled || !hips ||
            (!skin.isVisible && animator.cullingMode!=AnimatorCullingMode.AlwaysAnimate)) return;
        if (!settled)
        {
            var state=animator.GetCurrentAnimatorStateInfo(0);
            bool stable=!animator.IsInTransition(0) && state.IsName(Names[(int)Current]);
            if (stable && Current == Motion.Idle && animator.runtimeAnimatorController.name == "AC_Mage")
            {
                PlantMageBoots(state);
                return;
            }
            var phases=Current==Motion.Walking ? runLift : Current==Motion.Idle ? idleLift : null;
            if (stable && state.loop && phases!=null)
            {
                int index=Mathf.RoundToInt(Mathf.Repeat(state.normalizedTime,1f)*phases.Length)%phases.Length;
                lift=phases[index] ?? MeasureLift();
                phases[index]=lift;
            }
            else
            {
                lift=MeasureLift();
                settled=stable && !state.loop && state.normalizedTime>=1;
            }
        }
        if (lift!=0) hips.position+=Vector3.up*(lift*Mathf.Abs(transform.lossyScale.y));
    }

    private float MeasureLift()
    {
        if (!contactMesh) contactMesh=new Mesh { name="Battle pose contact" };
        skin.BakeMesh(contactMesh);
        contactMesh.GetVertices(contactVertices);
        // BakeMesh already includes the renderer scale in the skinned vertices.
        var up=skin.transform.InverseTransformDirection(Vector3.up);
        float bottom=float.PositiveInfinity;
        foreach (var vertex in contactVertices)
            bottom=Mathf.Min(bottom,Vector3.Dot(vertex,up));
        float size=Mathf.Max(.001f,Mathf.Abs(transform.lossyScale.y));
        float depth=transform.position.y-skin.transform.position.y-bottom;
        return Mathf.Clamp(depth/size-.008f,0,.24f);
    }

    private void OnDestroy()
    {
        if (contactMesh) Destroy(contactMesh);
    }

    private void LateUpdate()
    {
        if (!animator || !animator.isActiveAndEnabled) return;
        grip?.Apply();
        GroundPose();
    }

    // Called only when Druid switches its visible rig. Keeps the same BattleCharacterAnimator.
    public void UseAnimator(Animator nextAnimator)
    {
        if (nextAnimator == null) return;
        EndRun();
        skin=null;
        hips=null;
        System.Array.Clear(runLift,0,runLift.Length);
        System.Array.Clear(idleLift,0,idleLift.Length);
        System.Array.Clear(mageSoles,0,mageSoles.Length);
        settled=false;
        animator = nextAnimator;
        grip = null;
        if (inBattle) EnterBattle();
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
        // A pending attack or movement coroutine can finish after a lethal hit.
        if (motion != Motion.Death && Current == Motion.Death &&
            TryGetComponent<BattleUnit>(out var unit) && !unit.IsAlive) return;

        if (motion!=Motion.Walking) EndRun();
        if (motion!=Current) settled=false;
        Current = motion;
        if (TryGetComponent<SampledBossSpells>(out var spells)) spells.React(motion);
        if (animator == null || animator.runtimeAnimatorController == null) return;

        // The extra layer plays Knight's idle over every avatar's neck and head.
        // Preserve the gaze authored in each Humanoid clip.
        int headFix = animator.GetLayerIndex("HeadFix");
        if (headFix >= 0)
            animator.SetLayerWeight(headFix, 0f);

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


