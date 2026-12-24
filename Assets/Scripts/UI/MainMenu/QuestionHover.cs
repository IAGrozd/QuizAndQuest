using UnityEngine;
using UnityEngine.EventSystems;

public sealed class QuestionHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public TMPro.TMP_Text prompt, attempts;
    public System.Action enter, exit;
    UnityEngine.UI.Image background;
    Color normalColor;

    void Awake()
    {
        background = GetComponent<UnityEngine.UI.Image>();
        if (background) normalColor = background.color;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (background) background.color = Color.Lerp(normalColor, new Color32(255, 197, 98, 255), .13f);
        enter?.Invoke();
    }

    void OnDisable()
    {
        if (background) background.color = normalColor;
    }

    public void OnPointerExit(PointerEventData e)
    {
        if (background) background.color = normalColor;
        exit?.Invoke();
    }
    public void OnPointerClick(PointerEventData e) => enter?.Invoke();
}
