using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

public class BattleTargetSelector : MonoBehaviour
{
    [SerializeField] private Camera battleCamera;
    [SerializeField] private GameObject selectionHintPanel;
    [SerializeField] private Button confirmMultiTargetButton;
    [SerializeField] private Button cancelButton;

    private Action<List<BattleUnit>> callback;
    private readonly List<BattleUnit> eligible = new List<BattleUnit>();
    private readonly List<BattleUnit> selected = new List<BattleUnit>();
    private int maxTargets;
    private bool informationOnly;
    private TMP_Text titleText;
    private TMP_Text selectionText;
    private Text legacyTitleText;
    private Text legacySelectionText;
    private string defaultTitle;
    private string defaultSelectionText;

    public bool IsSelecting => callback != null;
    void TutorialTargets(TutorialFocus marker)
    {
        if (!IsSelecting) return;
        if (informationOnly || selected.Count > 0)
        {
            marker.Mark(confirmMultiTargetButton);
            return;
        }
        foreach (var unit in eligible)
            if (unit && unit.IsAlive && marker.MarkUnit(unit.GetComponentInChildren<Collider>(), battleCamera)) break;
    }
    public event Action<List<BattleUnit>> OnSelectionChanged;

    private void NotifySelectionChanged()
    {
        OnSelectionChanged?.Invoke(new List<BattleUnit>(selected));
    }

    private void ResolveButtons()
    {
        if (selectionHintPanel == null) return;

        // Include inactive children: CancelButton may be disabled in the prefab.
        Transform title = FindChild(selectionHintPanel.transform, "Title");
        Transform selection = FindChild(selectionHintPanel.transform, "SelectionText");
        if (titleText == null && title != null) titleText = title.GetComponent<TMP_Text>();
        if (selectionText == null && selection != null) selectionText = selection.GetComponent<TMP_Text>();
        if (legacyTitleText == null && title != null) legacyTitleText = title.GetComponent<Text>();
        if (legacySelectionText == null && selection != null) legacySelectionText = selection.GetComponent<Text>();
        Button[] buttons = selectionHintPanel.GetComponentsInChildren<Button>(true);
        foreach (Button button in buttons)
        {
            if (cancelButton == null && button.name == "CancelButton")
                cancelButton = button;
            if (confirmMultiTargetButton == null && button.name == "ConfirmMultiTargetButton")
                confirmMultiTargetButton = button;
        }

        // Remove only our own callbacks; keep unrelated Inspector listeners intact.
        if (confirmMultiTargetButton != null)
        {
            confirmMultiTargetButton.onClick.RemoveListener(Confirm);
            confirmMultiTargetButton.onClick.AddListener(Confirm);
        }
        if (cancelButton != null)
        {
            cancelButton.onClick.RemoveListener(Cancel);
            cancelButton.onClick.AddListener(Cancel);
        }
    }

    private static Transform FindChild(Transform root, string childName)
    {
        if (root.name == childName) return root;
        foreach (Transform child in root)
        {
            Transform result = FindChild(child, childName);
            if (result != null) return result;
        }
        return null;
    }

    private void SetPanelText(string title, string description)
    {
        if (titleText != null) titleText.text = string.IsNullOrEmpty(title) ? defaultTitle : title;
        if (selectionText != null) selectionText.text = string.IsNullOrEmpty(description) ? defaultSelectionText : description;
        if (legacyTitleText != null) legacyTitleText.text = string.IsNullOrEmpty(title) ? defaultTitle : title;
        if (legacySelectionText != null) legacySelectionText.text = string.IsNullOrEmpty(description) ? defaultSelectionText : description;
    }

    private void Awake()
    {
        ResolveButtons();
        defaultTitle = titleText != null ? titleText.text : (legacyTitleText != null ? legacyTitleText.text : "");
        defaultSelectionText = selectionText != null ? selectionText.text : (legacySelectionText != null ? legacySelectionText.text : "");
        if (selectionHintPanel != null) selectionHintPanel.SetActive(false);
    }

    public void Begin(List<BattleUnit> available, int maximum, Action<List<BattleUnit>> onSelected,
        string title = null, string description = null)
    {
        informationOnly = false;
        eligible.Clear();
        selected.Clear();
        if (available != null)
            foreach (BattleUnit unit in available)
                if (unit != null && unit.IsAlive) eligible.Add(unit);

        maxTargets = Mathf.Max(1, maximum);
        callback = onSelected;
        NotifySelectionChanged();

        if (battleCamera == null) battleCamera = Camera.main;
        QuestTutorial.Point(TutorialTargets);
        ResolveButtons();
        SetPanelText(title, description);

        if (selectionHintPanel != null) selectionHintPanel.SetActive(true);
        if (confirmMultiTargetButton != null)
            confirmMultiTargetButton.gameObject.SetActive(maxTargets > 1);
        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(true);
            cancelButton.interactable = true;
        }
        else
        {
            Debug.LogWarning("BattleTargetSelector: CancelButton was not found. Assign SelectionHintPanel and check that it contains a child named CancelButton.", this);
        }
    }

    // Self-target and area effects have no target to click. They still show the
    // same information panel, and the player must explicitly Confirm or Cancel.
    public void BeginInformation(Action<List<BattleUnit>> onConfirmed, string title, string description)
    {
        eligible.Clear();
        selected.Clear();
        informationOnly = true;
        QuestTutorial.Point(TutorialTargets);
        callback = onConfirmed;
        maxTargets = 1;
        ResolveButtons();
        SetPanelText(title, description);
        if (selectionHintPanel != null) selectionHintPanel.SetActive(true);
        if (confirmMultiTargetButton != null)
        {
            confirmMultiTargetButton.gameObject.SetActive(true);
            confirmMultiTargetButton.interactable = true;
        }
        if (cancelButton != null)
        {
            cancelButton.gameObject.SetActive(true);
            cancelButton.interactable = true;
        }
    }

    private void Update()
    {
        if (BattlePause.BlockInput || !IsSelecting || informationOnly || !Input.GetMouseButtonDown(0) || battleCamera == null) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Ray ray = battleCamera.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f, ~0, QueryTriggerInteraction.Collide)) return;

        BattleUnit clicked = hit.collider.GetComponentInParent<BattleUnit>();
        if (clicked == null || !eligible.Contains(clicked) || !clicked.IsAlive) return;

        if (maxTargets == 1)
        {
            GameSounds.Play(GameSounds.Bank?.Target);
            selected.Add(clicked);
            NotifySelectionChanged();
            Confirm();
            return;
        }

        if (selected.Remove(clicked)) GameSounds.Play(GameSounds.Bank?.Unequip);
        else if (selected.Count < maxTargets)
        {
            selected.Add(clicked);
            GameSounds.Play(GameSounds.Bank?.Target);
        }
        NotifySelectionChanged();
        Debug.Log($"Targets selected: {selected.Count}/{maxTargets}", this);
    }

    public void Confirm()
    {
        if (callback == null || (!informationOnly && selected.Count == 0)) return;
        Action<List<BattleUnit>> done = callback;
        List<BattleUnit> result = new List<BattleUnit>(selected);
        Close();
        done(result);
    }

    public void Cancel()
    {
        Action<List<BattleUnit>> done = callback;
        Close();
        done?.Invoke(null);
    }

    public void Close()
    {
        callback = null;
        informationOnly = false;
        SetPanelText(null, null);
        eligible.Clear();
        selected.Clear();
        if (selectionHintPanel != null) selectionHintPanel.SetActive(false);
    }
}
