
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class MainMenuPlayAvailability : MonoBehaviour
{
    private Button playButton;
    private GameManager gameManager;

    private void Awake()
    {
        playButton = GetComponent<Button>();
    }

    private void Start()
    {
        gameManager = GameManager.Instance;

        if (gameManager == null)
        {
            Debug.LogError(
                "MainMenuPlayAvailability: GameManager not found!",
                this
            );

            playButton.interactable = false;
            return;
        }

        gameManager.OnHeroSelectionChanged += RefreshPlayButton;

        RefreshPlayButton();
    }

    private void OnDestroy()
    {
        if (gameManager != null)
            gameManager.OnHeroSelectionChanged -= RefreshPlayButton;
    }

    private void RefreshPlayButton()
    {
        bool hasHero = false;

        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot hero = gameManager.GetSelectedHero(i);

            if (hero != null && hero.Prefab != null)
            {
                hasHero = true;
                break;
            }
        }

        playButton.interactable = hasHero;
    }
}
