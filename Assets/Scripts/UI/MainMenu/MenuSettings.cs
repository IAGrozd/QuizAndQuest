using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class MenuSettings : MonoBehaviour
{
    [SerializeField] GameObject settings;
    [SerializeField] Button quit;

    void Awake() => quit.onClick.AddListener(Quit);

    void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        // The profile editor handles Escape itself later in this frame.
        if (!settings.activeSelf && FindAnyObjectByType<PlayerProfileView>()) return;
        settings.SetActive(!settings.activeSelf);
    }

    public static void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
