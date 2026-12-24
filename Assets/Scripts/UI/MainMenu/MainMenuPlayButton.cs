
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuPlayButton : MonoBehaviour
{
    [Header("Temporary Direct Battle Launch")]
    [SerializeField] private string battleSceneName = "Map_1";

    public void Play()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("GameManager not found!");
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(battleSceneName))
        {
            Debug.LogError(
                $"Battle Scene '{battleSceneName}' is not in Build Profiles!"
            );
            return;
        }

        Debug.Log(
            $"Starting Level {GameManager.Instance.SelectedLevel}" +
            $" on Map {GameManager.Instance.SelectedMapId}"
        );

        GameSounds.Play(GameSounds.Bank?.Play);
        SceneManager.LoadScene(battleSceneName);
    }
}
