using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class BattleGameOver : MonoBehaviour
{
    [SerializeField] RewardArt rays;
    [SerializeField] CanvasGroup fade;
    [SerializeField] Button retry;
    [SerializeField] Button mainMenu;

    [Header("Animation")]
    [SerializeField, Min(0)] float revealDelay = .75f;
    [SerializeField, Min(0)] float fadeDuration = .4f;
    [SerializeField] float rotationSpeed = 10f;

    float elapsed;
    bool loading;

    public static void Show(BattleHeroActionPanel actions)
    {
        if (!actions || !actions.GameOverPrefab)
        {
            Debug.LogError("Assign the Game Over prefab on CombatUI.", actions);
            return;
        }

        Instantiate(actions.GameOverPrefab);
        GameSounds.Play(GameSounds.Bank?.Defeat);
        var pause = FindFirstObjectByType<BattlePause>();
        if (pause) pause.enabled = false;
        var hud = actions.Hud;
        if (!hud.TryGetComponent<CanvasGroup>(out var group))
            group = hud.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0;
        group.interactable = group.blocksRaycasts = false;
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }

    void Awake()
    {
        fade.alpha = 0;
        fade.interactable = false;
        retry.onClick.AddListener(() => Load(SceneManager.GetActiveScene().name));
        mainMenu.onClick.AddListener(() => Load("SampleScene"));
    }

    void Load(string scene)
    {
        if (loading) return;
        loading = true;
        fade.interactable = false;
        SceneManager.LoadScene(scene);
    }

    void Update()
    {
        if (rays) rays.transform.Rotate(0, 0, rotationSpeed * Time.unscaledDeltaTime);
        if (loading || fade.interactable) return;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < revealDelay) return;
        fade.alpha = fadeDuration > 0 ? Mathf.SmoothStep(0, 1, (elapsed - revealDelay) / fadeDuration) : 1;
        if (fade.alpha < 1) return;
        fade.interactable = true;
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(retry.gameObject);
    }
}
