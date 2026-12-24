
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Button))]
public class LevelButtonUI : MonoBehaviour
{
    [Header("Level Identification")]
    [SerializeField] private string levelId = "main_001";
    internal bool IsFirstLevel => levelId == "main_001";

    [Header("Temporary Battle Scene")]
    [SerializeField] private string battleSceneName = "Map_1";

    [Header("Visual State")]
    [SerializeField] private GameObject lockedIndicator;
    [SerializeField] private GameObject completedIndicator;

    private Button button;
    private LevelProgressSystem progress;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void Start()
    {
        GameManager manager = GameManager.Instance;

        if (manager == null)
        {
            Debug.LogError("GameManager not found!", this);
            button.interactable = false;
            return;
        }

        progress = manager.GetComponent<LevelProgressSystem>();

        RefreshButton();
    }

    private void OnEnable()
    {
        if (progress != null)
            RefreshButton();
    }

    internal void RefreshButton()
    {
        if (progress == null || !progress.IsReady ||
            !progress.TryGetLevel(levelId, out var info))
        {
            button.interactable = false;
            return;
        }

        bool unlocked = progress.IsUnlocked(levelId);

        button.interactable = progress.CanStart(levelId);

        if (lockedIndicator != null)
            lockedIndicator.SetActive(!unlocked);

        if (completedIndicator != null)
            completedIndicator.SetActive(false);
    }

    public void PlayLevel()
    {
        if (progress == null || !progress.IsReady ||
            !progress.CanStart(levelId))
        {
            Debug.LogWarning($"Level {levelId} is locked!");
            return;
        }

        if (!progress.TryGetLevel(levelId, out var info))
            return;

        if (GameManager.Instance == null)
            return;

        if (!Application.CanStreamedLevelBeLoaded(battleSceneName))
        {
            Debug.LogError(
                $"Scene '{battleSceneName}' is missing from Build Profiles!"
            );
            return;
        }

        GameManager.Instance.SelectLevel(info);
        GameSounds.Play(GameSounds.Bank?.Level);

        Debug.Log($"Starting level: {levelId}");

        SceneManager.LoadScene(battleSceneName);
    }
}
