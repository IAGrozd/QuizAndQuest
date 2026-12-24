using UnityEngine;

public sealed class CitadelMotion : MonoBehaviour
{
    public enum Mode { Spin, Float, Slide, Swing, Formula }
    public Mode mode;
    public Vector3 axis = Vector3.up;
    public float speed = 1, amplitude = 1, phase;
    Vector3 origin, scale;
    Quaternion initial;

    void Awake()
    {
        origin = transform.localPosition;
        scale = transform.localScale;
        initial = transform.localRotation;
    }

    void Update()
    {
        float t = Time.time * speed + phase;
        float wave = Mathf.Sin(t);
        switch (mode)
        {
            case Mode.Spin:
                transform.localRotation = initial * Quaternion.AngleAxis(t, axis);
                break;
            case Mode.Float:
                transform.localPosition = origin + axis * (amplitude * wave);
                transform.localRotation = initial * Quaternion.Euler(0, 17 * wave, 0);
                break;
            case Mode.Slide:
                transform.localPosition = origin + axis * (amplitude * Mathf.SmoothStep(0,1, .5f+.72f*wave));
                break;
            case Mode.Swing:
                transform.localRotation = initial * Quaternion.AngleAxis(amplitude * wave, axis);
                break;
            case Mode.Formula:
                transform.localScale = scale * Mathf.SmoothStep(0,1,.65f+wave);
                transform.localPosition = origin + axis * (amplitude * wave);
                break;
        }
    }
}
