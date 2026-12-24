using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BattleHeroLives : MonoBehaviour
{
    [System.Serializable]
    private sealed class Slot
    {
        public Image track, missingHealth, portrait;
        public TextMeshProUGUI label;
        public HeroKnowledgeIcon knowledge;
        public ReviveIndicator revive;
        [System.NonSerialized] public BattleUnit unit;
        [System.NonSerialized] public BattleCombatStats stats;
        [System.NonSerialized] public int displayed;
        [System.NonSerialized] public Color tint;
        [System.NonSerialized] public Vector3 scale;
    }

    [SerializeField] private Slot[] slots;
    private bool initialized;
    private BattleTurnManager turns;

    private void Awake() => Initialize();

    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        foreach (var slot in slots)
        {
            slot.tint = slot.portrait.color;
            slot.scale = slot.portrait.rectTransform.localScale;
            slot.track.gameObject.SetActive(false);
        }
    }

    public void Bind(IReadOnlyList<BattleUnit> heroes, GameData data, BattleTurnManager manager)
    {
        Initialize();
        turns = manager;
        foreach (var slot in slots) slot.stats = null;
        foreach (var hero in heroes)
        {
            if (hero == null || hero.Slot < 0 || hero.Slot >= slots.Length) continue;
            var slot = slots[hero.Slot];
            slot.unit = hero;
            slot.stats = hero.GetComponent<BattleCombatStats>();
            if (slot.stats == null) continue;
            Sprite sprite = null;
            HeroDefinition definition = null;
            if (data != null && data.Heroes.TryGetValue(slot.stats.DefinitionId, out definition))
                sprite = HeroAvatarLoader.LoadSprite(definition.Avatar);
            slot.knowledge.Show(definition);
            slot.portrait.sprite = sprite;
            slot.portrait.enabled = sprite != null;
            if (sprite != null)
            {
                float aspect = sprite.rect.width / sprite.rect.height;
                slot.portrait.rectTransform.localScale =
                    Vector3.Scale(slot.scale, new Vector3(Mathf.Max(1, aspect), Mathf.Max(1, 1 / aspect), 1));
            }
            slot.displayed = -1;
        }
        foreach (var slot in slots)
            slot.track.gameObject.SetActive(slot.stats != null);
        LateUpdate();
    }

    private void LateUpdate()
    {
        foreach (var slot in slots)
        {
            var stats = slot.stats;
            if (stats == null) continue;
            // A ritual can be applied without any change in HP.
            slot.revive.Show(turns != null ? turns.ActiveRevivePercent(slot.unit) : 0);
            if (stats.Hp == slot.displayed) continue;
            slot.displayed = stats.Hp;
            slot.label.text = stats.Hp.ToString();
            slot.missingHealth.fillAmount = stats.MaxHp > 0 ? 1f - (float)stats.Hp / stats.MaxHp : 1f;
            slot.portrait.color = stats.Hp == 0 ? slot.tint * Color.gray : slot.tint;
        }
    }
}
