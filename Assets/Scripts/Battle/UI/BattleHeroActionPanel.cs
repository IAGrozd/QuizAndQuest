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
    private Action attack, pass;
    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (attackButton != null) attackButton.onClick.AddListener(() => { Action a = attack; Hide(); a?.Invoke(); });
        if (passButton != null) passButton.onClick.AddListener(() => { Action a = pass; Hide(); a?.Invoke(); });
        // Special abilities need separate target/mana/effect handlers and are intentionally unavailable in V2.
        if (abilityButton != null) abilityButton.interactable = false;
    }
    public void Show(string unitName, Action onAttack, Action onPass)
    {
        attack = onAttack; pass = onPass;
        if (title != null) title.text = unitName + " — choose action";
        if (panel != null) panel.SetActive(true);
    }
    public void Hide() { attack = null; pass = null; if (panel != null) panel.SetActive(false); }
}
