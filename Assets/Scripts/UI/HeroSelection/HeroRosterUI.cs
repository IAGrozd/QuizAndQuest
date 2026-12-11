using System.Collections.Generic;
using UnityEngine;

public class HeroRosterUI : MonoBehaviour
{
    [SerializeField] private Transform buttonsContainer;
    [SerializeField] private HeroAvatarHoverButton buttonPrefab;
    [SerializeField] private HeroTooltipUI tooltipUI;

    private readonly List<GameObject> spawnedButtons = new List<GameObject>();

    private void OnEnable()
    {
        RebuildRoster();
    }

    public void RebuildRoster()
    {
        ClearButtons();

        if (GameManager.Instance == null || !GameManager.Instance.IsReady || GameManager.Instance.Data == null)
            return;

        if (buttonsContainer == null || buttonPrefab == null)
            return;

        foreach (HeroDefinition hero in GameManager.Instance.Data.Heroes.Values)
        {
            HeroAvatarHoverButton slot = Instantiate(buttonPrefab, buttonsContainer);
            spawnedButtons.Add(slot.gameObject);

            Sprite avatarSprite = HeroAvatarLoader.LoadSprite(hero.Avatar);
            slot.Bind(hero, avatarSprite, tooltipUI, HandleHeroClicked);
        }
    }

    private void HandleHeroClicked(HeroDefinition hero)
    {
        if (hero == null || GameManager.Instance == null)
            return;

        // Поставя героя в първия свободен слот (0..2) в GameManager
        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot slot = GameManager.Instance.GetSelectedHero(i);
            if (slot == null || string.IsNullOrEmpty(slot.HeroId))
            {
                GameManager.Instance.SetSelectedHero(i, hero.Id, slot != null ? slot.Prefab : null);
                return;
            }
        }

        // Ако всички слотове са заети, заменя първия слот
        HeroSelectionSlot firstSlot = GameManager.Instance.GetSelectedHero(0);
        GameManager.Instance.SetSelectedHero(0, hero.Id, firstSlot != null ? firstSlot.Prefab : null);
    }

    private void ClearButtons()
    {
        for (int i = 0; i < spawnedButtons.Count; i++)
        {
            if (spawnedButtons[i] != null)
                Destroy(spawnedButtons[i]);
        }
        spawnedButtons.Clear();
    }
}