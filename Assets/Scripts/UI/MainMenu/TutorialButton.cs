using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class TutorialButton : MonoBehaviour
{
    [SerializeField] GameObject settings;

    void Awake() => GetComponent<Button>().onClick.AddListener(StartGuide);

    void StartGuide()
    {
        settings.SetActive(false);
        QuestTutorial.Replay();
    }
}
