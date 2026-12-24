
using System.Collections;
using UnityEngine;

public class BattleCameraController : MonoBehaviour
{
    [Header("Walking Camera")]
    [SerializeField]
    private Vector3 walkingPosition =
        new Vector3(-4.5f, 4.65f, -15.35f);

    [SerializeField]
    private Vector3 walkingRotation =
        new Vector3(8f, 3.5f, 0f);

    [Header("Battle Camera")]
    [SerializeField]
    private Vector3 battlePosition =
        new Vector3(-5.3f, 5.2f, -14.5f);

    [SerializeField]
    private Vector3 battleRotation =
        new Vector3(10f, 9.5f, 0f);

    [Header("Transition Settings")]
    [Min(0f)]
    [SerializeField] private float transitionDuration = 1.5f;

    public bool IsTransitioning { get; private set; }

    public void SnapToWalkingPose()
    {
        transform.localPosition = walkingPosition;
        transform.localRotation = Quaternion.Euler(walkingRotation);
    }

    public IEnumerator TransitionToBattle()
    {
        yield return TransitionTo(
            battlePosition,
            battleRotation
        );
    }

    public IEnumerator TransitionToWalking()
    {
        yield return TransitionTo(
            walkingPosition,
            walkingRotation
        );
    }

    private IEnumerator TransitionTo(
        Vector3 targetPosition,
        Vector3 targetRotation
    )
    {
        IsTransitioning = true;

        Vector3 startPosition = transform.localPosition;
        Quaternion startRotation = transform.localRotation;
        Quaternion endRotation = Quaternion.Euler(targetRotation);

        if (transitionDuration <= 0f)
        {
            transform.localPosition = targetPosition;
            transform.localRotation = endRotation;

            IsTransitioning = false;
            yield break;
        }

        float elapsedTime = 0f;

        while (elapsedTime < transitionDuration)
        {
            elapsedTime += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsedTime / transitionDuration
            );

            // Start and finish with zero velocity and acceleration.
            t = t * t * t * (t * (6f * t - 15f) + 10f);

            transform.localPosition = Vector3.Lerp(
                startPosition,
                targetPosition,
                t
            );

            transform.localRotation = Quaternion.Slerp(
                startRotation,
                endRotation,
                t
            );

            yield return null;
        }

        transform.localPosition = targetPosition;
        transform.localRotation = endRotation;

        IsTransitioning = false;
    }
}
