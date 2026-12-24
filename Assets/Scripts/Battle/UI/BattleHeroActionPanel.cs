using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleHeroActionPanel : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text title;
    [SerializeField] private Button attackButton;
    [SerializeField] private BattleGameOver gameOverPrefab;
    public BattleGameOver GameOverPrefab => gameOverPrefab;
    public Canvas Hud => panel.GetComponentInParent<Canvas>(true).rootCanvas;
    [SerializeField] private Button abilityButton;
    [SerializeField] private Button passButton;
    public Image portrait;
    public HeroKnowledgeIcon knowledge;
    private Action attack, pass, ability;
    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (attackButton != null) attackButton.onClick.AddListener(() => { Action a = attack; Hide(); a?.Invoke(); });
        if (passButton != null) passButton.onClick.AddListener(() => { Action a = pass; Hide(); a?.Invoke(); });
        if (abilityButton != null)
        {
            abilityButton.interactable = false;
            abilityButton.onClick.AddListener(() => { Action a = ability; Hide(); a?.Invoke(); });
        }
    }
    public void Show(string unitName, Action onAttack, Action onPass)
    {
        Show(unitName, onAttack, null, onPass, false);
    }
    public void Show(string unitName, Action onAttack, Action onAbility, Action onPass, bool abilityAvailable, HeroDefinition hero = null)
    {
        attack = onAttack; ability = onAbility; pass = onPass;
        QuestTutorial.Point(marker => marker.Mark(attackButton));
        if (title != null) title.text = "Choose action";
        if (portrait)
        {
            portrait.sprite = hero == null ? null : HeroAvatarLoader.LoadSprite(hero.Avatar);
            portrait.transform.parent.gameObject.SetActive(portrait.sprite != null);
            if (portrait.sprite)
            {
                var size = portrait.sprite.rect.size;
                portrait.rectTransform.localScale = new Vector3(Mathf.Max(1, size.x / size.y), Mathf.Max(1, size.y / size.x), 1);
            }
        }
        if (knowledge) knowledge.Show(hero);
        if (abilityButton != null) abilityButton.interactable = abilityAvailable && onAbility != null;
        if (panel != null) panel.SetActive(true);
    }
    public void Hide() { attack = null; pass = null; ability = null; if (panel != null) panel.SetActive(false); }

    // Keep the pending hero decision and its callbacks while aiming an item.
    public void SetItemTargeting(bool active)
    {
        if (panel != null && attack != null) panel.SetActive(!active);
    }
}
