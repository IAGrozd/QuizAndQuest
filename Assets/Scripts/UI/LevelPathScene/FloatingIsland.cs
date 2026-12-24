using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class FloatingIsland : MonoBehaviour
{
    [SerializeField, Min(0f), Tooltip("Maximum vertical offset from the starting position, in Canvas units.")]
    private float distance = 12f;

    [SerializeField, Min(0f), Tooltip("Full cycles per minute. 10 means one cycle every 6 seconds. Set to 0 to pause.")]
    private float speed = 10f;

    private RectTransform rect;
    private float startY;
    private float phase;

    private void OnEnable()
    {
        rect = (RectTransform)transform;
        startY = rect.anchoredPosition.y;
        phase = 0f;
    }

    private void Update()
    {
        phase = Mathf.Repeat(phase + Time.unscaledDeltaTime * speed / 60f, 1f);
        SetHeight(startY + distance * Mathf.Sin(phase * 2f * Mathf.PI));
    }

    private void OnDisable()
    {
        if (rect != null) SetHeight(startY);
    }

    private void SetHeight(float y)
    {
        Vector2 position = rect.anchoredPosition;
        position.y = y;
        rect.anchoredPosition = position;
    }
}
