
using System;
using System.Collections;
using UnityEngine;

public class BattleStageMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float stoppingDistance = 0.05f;

    private Coroutine movementCoroutine;

    public bool IsMoving => movementCoroutine != null;
    public float MoveSpeed => moveSpeed;

    public void MoveTo(Transform target, Action onArrival)
    {
        if (target == null)
            return;

        if (movementCoroutine != null)
            StopCoroutine(movementCoroutine);

        movementCoroutine = StartCoroutine(
            MoveRoutine(target, onArrival)
        );
    }

    private IEnumerator MoveRoutine(
        Transform target,
        Action onArrival
    )
    {
        float fixedY = transform.position.y;

        while (target != null)
        {
            Vector3 destination = new Vector3(
                target.position.x,
                fixedY,
                target.position.z
            );

            if (Vector3.Distance(transform.position, destination)
                <= stoppingDistance)
            {
                transform.position = destination;
                break;
            }

            transform.position = Vector3.MoveTowards(
                transform.position,
                destination,
                moveSpeed * Time.deltaTime
            );

            yield return null;
        }

        movementCoroutine = null;

        if (target != null)
            onArrival?.Invoke();
    }
}
