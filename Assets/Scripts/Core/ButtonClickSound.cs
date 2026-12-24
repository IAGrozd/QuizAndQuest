using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ButtonClickSound : MonoBehaviour, IPointerClickHandler, ISubmitHandler
{
    Button button;
    void Awake() => button = GetComponent<Button>();

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left) OnSubmit(e);
    }

    public void OnSubmit(BaseEventData e)
    {
        if (button && button.enabled && button.IsInteractable()) GameSounds.Click();
    }
}
