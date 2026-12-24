using UnityEngine;

public sealed class LogicMotion : MonoBehaviour
{
    public Vector3 degreesPerSecond;
    [Min(0)] public float lift = .32f;
    public float frequency = .18f;
    public float phase;
    Vector3 origin;
    Quaternion initial;
    float elapsed;

    void Awake()
    {
        origin = transform.localPosition;
        initial = transform.localRotation;
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        transform.localPosition = origin + Vector3.up *
            (lift * Mathf.Sin(elapsed * frequency * 2 * Mathf.PI + phase));
        transform.localRotation = initial * Quaternion.Euler(degreesPerSecond * elapsed);
    }
}
