using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class BattleTurnOrderUI : MonoBehaviour
{
    [Serializable]
    private class Slot
    {
        public Image frame;
        public Image background;
        public Image portrait;
    }

    [SerializeField] private Slot[] slots;
    [SerializeField] private Color heroColor = new Color32(38, 189, 176, 255);
    [SerializeField] private Color enemyColor = new Color32(226, 73, 71, 255);
    [SerializeField] private Color heroBackground = new Color32(20, 61, 71, 255);
    [SerializeField] private Color enemyBackground = new Color32(78, 26, 43, 255);

    private readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
    private bool enemiesLoaded;
    RectTransform strip;
    Vector2 originalPosition;

    void Awake()
    {
        strip = (RectTransform)transform;
        originalPosition = strip.anchoredPosition;
    }

    void LateUpdate()
    {
        float offset = QuestTutorial.TurnOrderOffset(strip.rect.width * strip.localScale.x * .5f);
        var position = originalPosition + Vector2.right * offset;
        if (strip.anchoredPosition != position) strip.anchoredPosition = position;
    }

    private Sprite PortraitFor(BattleUnit unit)
    {
        var stats = unit.GetComponent<BattleCombatStats>();
        if (stats == null || string.IsNullOrEmpty(stats.DefinitionId)) return null;
        string id = stats.DefinitionId;
        if (unit.Team == BattleUnit.Side.Enemy && !enemiesLoaded)
        {
            foreach (var sprite in Resources.LoadAll<Sprite>("Enemies/Avatars"))
                portraits[sprite.name] = sprite;
            enemiesLoaded = true;
        }
        if (portraits.TryGetValue(id, out var cached)) return cached;
        // Keep the original sprite name for previously collected portraits.
        if (id == "Berserker_GeometricGuardian" &&
            portraits.TryGetValue("Bandit_GeometricGuardian", out var guardian))
            return portraits[id] = guardian;
        var data = GameManager.Instance?.Data;
        Sprite result = null;
        if (unit.Team == BattleUnit.Side.Hero && data != null && data.Heroes.TryGetValue(id, out var hero))
            result = HeroAvatarLoader.LoadSprite(hero.Avatar);
        if (result == null) Debug.LogWarning($"Missing turn portrait for {id}", unit);
        portraits[id] = result;
        return result;
    }

    private void Display(int index, BattleUnit unit)
    {
        var slot = slots[index];
        bool hero = unit.Team == BattleUnit.Side.Hero;
        // Turn_1 keeps its own Inspector highlight regardless of the acting team.
        if (index != 0) slot.frame.color = hero ? heroColor : enemyColor;
        slot.background.color = hero ? heroBackground : enemyBackground;
        slot.portrait.sprite = PortraitFor(unit);
        slot.portrait.enabled = slot.portrait.sprite != null;
        slot.frame.gameObject.SetActive(true);
    }

    public void Show(BattleUnit current, Queue<BattleUnit> upcoming)
    {
        if (current == null || !current.IsAlive || slots.Length == 0)
        {
            Hide();
            return;
        }
        Display(0, current);
        int index = 1;
        foreach (var unit in upcoming)
        {
            if (index == slots.Length) break;
            if (unit != null && unit.IsAlive) Display(index++, unit);
        }
        for (; index < slots.Length; index++) slots[index].frame.gameObject.SetActive(false);
        gameObject.SetActive(true);
    }

    public void Hide() => gameObject.SetActive(false);
}
