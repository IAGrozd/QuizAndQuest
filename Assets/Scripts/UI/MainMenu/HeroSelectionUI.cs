
using System;
using UnityEngine;
using UnityEngine.UI;

public class HeroSelectionUI : MonoBehaviour
{
    [Serializable]
    public class HeroButtonEntry
    {
        public string HeroId;
        public GameObject HeroPrefab;
        public Button Button;
    }

    [Header("Available Heroes")]
    [SerializeField] private HeroButtonEntry[] heroes;

    [Header("Button Colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField]
    private Color selectedColor =
        new Color(0.5f, 1f, 0.5f, 1f);

    private GameManager gameManager;

    private void Start()
    {
        gameManager = GameManager.Instance;

        if (gameManager == null)
        {
            Debug.LogError("HeroSelectionUI: GameManager missing!", this);
            return;
        }

        for (int i = 0; i < heroes.Length; i++)
        {
            if (heroes[i] == null || heroes[i].Button == null)
                continue;

            int index = i;
            heroes[i].Button.onClick.AddListener(
                () => ToggleHero(index)
            );
        }

        gameManager.OnHeroSelectionChanged += RefreshUI;
        RefreshUI();
    }

    private void OnDestroy()
    {
        if (gameManager != null)
            gameManager.OnHeroSelectionChanged -= RefreshUI;

        // Do not remove other listeners from the buttons.
    }

    private void ToggleHero(int index)
    {
        if (gameManager == null ||
            heroes == null ||
            index < 0 ||
            index >= heroes.Length)
            return;

        HeroButtonEntry hero = heroes[index];

        if (hero == null ||
            hero.HeroPrefab == null ||
            string.IsNullOrWhiteSpace(hero.HeroId))
            return;

        // Remove hero if already selected.
        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot slot = gameManager.GetSelectedHero(i);

            if (slot != null && slot.HeroId == hero.HeroId)
            {
                gameManager.ClearSelectedHero(i);
                return;
            }
        }

        // Add hero to the first empty slot.
        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot slot = gameManager.GetSelectedHero(i);

            if (slot != null && slot.Prefab == null)
            {
                gameManager.SetSelectedHero(
                    i,
                    hero.HeroId,
                    hero.HeroPrefab
                );

                return;
            }
        }

        Debug.Log("HeroSelectionUI: All 3 hero slots are occupied.");
    }

    private void RefreshUI()
    {
        if (gameManager == null || heroes == null)
            return;

        foreach (HeroButtonEntry hero in heroes)
        {
            if (hero == null || hero.Button == null)
                continue;

            bool isSelected = false;

            for (int i = 0; i < 3; i++)
            {
                HeroSelectionSlot slot = gameManager.GetSelectedHero(i);

                if (slot != null && slot.HeroId == hero.HeroId)
                {
                    isSelected = true;
                    break;
                }
            }

            Image buttonImage = hero.Button.targetGraphic as Image;

            if (buttonImage != null)
            {
                buttonImage.color = isSelected
                    ? selectedColor
                    : normalColor;
            }
        }
    }
}
