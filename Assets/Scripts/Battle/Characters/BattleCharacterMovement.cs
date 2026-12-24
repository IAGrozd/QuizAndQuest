using System.Collections;
using UnityEngine;

// Actor-only movement. Does not move CenterBattleScene or the camera.
public class BattleCharacterMovement : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float speed = 3.5f;
    [SerializeField, Min(0.001f)] private float stopDistance = 0.05f;
    [SerializeField, Min(0f)] private float temporaryAttackDuration = 0.65f;
    [SerializeField] private float rotationSpeed = 600f;

    private BattleCharacterAnimator animation;
    private Transform originalParent;
    private Vector3 homeLocalPosition;
    private Quaternion homeLocalRotation;

    // Includes the idle wait for defensive items and the return trip.
    public bool IsOnAttackRun { get; private set; }

    public void CaptureHome()
    {
        originalParent = transform.parent;
        homeLocalPosition = transform.localPosition;
        homeLocalRotation = transform.localRotation;
        animation = GetComponent<BattleCharacterAnimator>();
    }

    public IEnumerator PerformTestAttack(Transform attackPoint)
    {
        if (animation == null) animation = GetComponent<BattleCharacterAnimator>();
        if (GetComponent<BattleUnit>() is BattleUnit unit && !unit.IsAlive) yield break;
        IsOnAttackRun = true;
        if (attackPoint != null)
        {
            animation?.SetMotion(BattleCharacterAnimator.Motion.Walking);
            yield return MoveTo(attackPoint.position);
        }

        if (GetComponent<BattleUnit>() is BattleUnit unitAfterApproach && !unitAfterApproach.IsAlive) yield break;
        animation?.SetMotion(BattleCharacterAnimator.Motion.Attack);
        yield return new WaitForSeconds(temporaryAttackDuration);

        if (GetComponent<BattleUnit>() is BattleUnit unitBeforeReturn && !unitBeforeReturn.IsAlive) yield break;
        animation?.SetMotion(BattleCharacterAnimator.Motion.Walking);
        Vector3 homeWorld = originalParent != null
            ? originalParent.TransformPoint(homeLocalPosition)
            : homeLocalPosition;
        yield return MoveTo(homeWorld);
        RestoreHome();
    }

    // Combat V2: separate approach and return so hit/dodge/counter occur at the attack point.
    public IEnumerator ApproachCombatTarget(Transform attackPoint)
    {
        if (animation == null) animation = GetComponent<BattleCharacterAnimator>();
        if (GetComponent<BattleUnit>() is BattleUnit unit && !unit.IsAlive) yield break;
        IsOnAttackRun = true;
        if (attackPoint != null)
        {
            animation?.SetMotion(BattleCharacterAnimator.Motion.Walking);
            yield return MoveTo(attackPoint.position);
        }
        if (GetComponent<BattleUnit>() is BattleUnit unitAfterArrival && !unitAfterArrival.IsAlive) yield break;
        animation?.SetMotion(BattleCharacterAnimator.Motion.Attack);
    }

    // Attack destination can be computed dynamically from the selected enemy's spawn point.
    // Existing Transform overload stays intact for enemy attacks and older callers.
    public IEnumerator ApproachCombatTarget(Vector3 worldPoint, Transform faceTarget = null, bool playAttackOnArrival = true)
    {
        IsOnAttackRun = true;
        if (animation == null) animation = GetComponent<BattleCharacterAnimator>();
        animation?.SetMotion(BattleCharacterAnimator.Motion.Walking);
        yield return MoveTo(worldPoint);

        if (GetComponent<BattleUnit>() is BattleUnit unitAfterMovement && !unitAfterMovement.IsAlive) yield break;

        if (faceTarget != null)
        {
            Vector3 direction = faceTarget.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(direction);
        }
        // Counterattack movement should finish at the destination without playing
        // the normal Attack animation just before CounterAttack.
        if (playAttackOnArrival)
            animation?.SetMotion(BattleCharacterAnimator.Motion.Attack);
        else
            animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
    }

    public IEnumerator ReturnFromCombatTarget()
    {
        var unit = GetComponent<BattleUnit>();
        if (unit != null && !unit.IsAlive) yield break;
        if (GetComponent<BattleUnit>() is BattleUnit unitBeforeReturn && !unitBeforeReturn.IsAlive) yield break;
        animation?.SetMotion(BattleCharacterAnimator.Motion.Walking);
        Vector3 homeWorld = originalParent != null
            ? originalParent.TransformPoint(homeLocalPosition)
            : homeLocalPosition;
        yield return MoveTo(homeWorld);
        RestoreHome();
    }

    private IEnumerator MoveTo(Vector3 worldPoint)
    {
        var unit = GetComponent<BattleUnit>();
        if (unit != null && !unit.IsAlive) yield break;
        float y = transform.position.y;
        Vector3 destination = new Vector3(worldPoint.x, y, worldPoint.z);
        float travelSpeed = TryGetComponent<ImmortalEmperorSpells>(out var emperor)
            ? emperor.WalkSpeed : TryGetComponent<SampledBossSpells>(out var sampled) && sampled.MotionSpeed>0
            ? sampled.MotionSpeed : speed * 2;
        if (TryGetComponent<SampledBossSpells>(out _)) travelSpeed *= SampledBossSpells.WalkRate;
        animation?.MatchRunSpeed(travelSpeed);
        while ((transform.position - destination).sqrMagnitude > stopDistance * stopDistance)
        {
            if (unit != null && !unit.IsAlive) yield break;
            Vector3 direction = destination - transform.position;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), rotationSpeed * Time.deltaTime);
            transform.position = Vector3.MoveTowards(transform.position, destination, travelSpeed * Time.deltaTime);
            yield return null;
        }
        if (unit != null && !unit.IsAlive) yield break;
        transform.position = destination;
    }

    public void RestoreHome()
    {
        // Dead heroes must remain at their death world position, even across stages.
        var currentUnit = GetComponent<BattleUnit>();
        if (currentUnit != null && currentUnit.Team == BattleUnit.Side.Hero && !currentUnit.IsAlive) return;
        if (originalParent != null)
        {
            transform.SetParent(originalParent, true);
            transform.localPosition = homeLocalPosition;
            transform.localRotation = homeLocalRotation;
        }
        else
        {
            transform.position = homeLocalPosition;
            transform.rotation = homeLocalRotation;
        }
        IsOnAttackRun = false;
        var unit = GetComponent<BattleUnit>();
        animation?.SetMotion(unit != null && !unit.IsAlive
            ? BattleCharacterAnimator.Motion.Death
            : BattleCharacterAnimator.Motion.Idle);
    }
}
