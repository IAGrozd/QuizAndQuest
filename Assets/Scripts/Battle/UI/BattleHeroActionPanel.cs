using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleHeroActionPanel : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text title;
    [SerializeField] private Button attackButton;
    [SerializeField] private Button abilityButton;
    [SerializeField] private Button passButton;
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
    public void Show(string unitName, Action onAttack, Action onAbility, Action onPass, bool abilityAvailable)
    {
        attack = onAttack; ability = onAbility; pass = onPass;
        if (title != null) title.text = unitName + " — choose action";
        if (abilityButton != null) abilityButton.interactable = abilityAvailable && onAbility != null;
        if (panel != null) panel.SetActive(true);
    }
    public void Hide() { attack = null; pass = null; ability = null; if (panel != null) panel.SetActive(false); }
}
