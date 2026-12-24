using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-500)]
public sealed class BattlePause : MonoBehaviour
{
    public Button gear, close, resume, lobby, exit;
    public GameObject overlay;
    public Button explanationButton;
    public TMPro.TMP_Text explanationLabel;
    const string ExplanationKey = "Battle.ShowExplanations";
    public static bool ShowExplanations => PlayerPrefs.GetInt(ExplanationKey, 1) != 0;
    void RefreshExplanationLabel()
    {
        explanationLabel.text = "Explanations   " + (ShowExplanations ? "ON" : "OFF");
    }

    static BattlePause instance;
    bool paused, previousAudioPause;
    float previousScale;
    int ignoreFrame = -1;
    GameObject previousFocus;

    public static bool BlockInput => instance && (instance.paused || instance.ignoreFrame == Time.frameCount);

    void Awake()
    {
        instance = this;
        if (explanationButton && explanationLabel)
        {
            RefreshExplanationLabel();
            explanationButton.onClick.AddListener(() =>
            {
                PlayerPrefs.SetInt(ExplanationKey, ShowExplanations ? 0 : 1);
                PlayerPrefs.Save();
                RefreshExplanationLabel();
            });
        }
        overlay.SetActive(false);
        gear.onClick.AddListener(Open);
        close.onClick.AddListener(Resume);
        resume.onClick.AddListener(Resume);
        lobby.onClick.AddListener(() => { Resume(); SceneManager.LoadScene("SampleScene"); });
        exit.onClick.AddListener(Exit);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (paused) Resume(); else Open();
        }
        if (Input.GetMouseButtonDown(0) && RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)gear.transform, Input.mousePosition))
            ignoreFrame = Time.frameCount;
    }

    public void Open()
    {
        if (paused) return;
        paused = true;
        previousScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        Time.timeScale = 0;
        AudioListener.pause = true;
        var events = EventSystem.current;
        previousFocus = events ? events.currentSelectedGameObject : null;
        overlay.SetActive(true);
        if (events) events.SetSelectedGameObject(resume.gameObject);
    }

    public void Resume()
    {
        if (!paused) return;
        Restore();
        overlay.SetActive(false);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(previousFocus);
    }

    void Restore()
    {
        PlayerPrefs.Save();
        paused = false;
        ignoreFrame = Time.frameCount;
        Time.timeScale = previousScale;
        AudioListener.pause = previousAudioPause;
    }

    void OnDisable()
    {
        if (paused) { Restore(); overlay.SetActive(false); }
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Exit()
    {
        Resume();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
