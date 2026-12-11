using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
    public bool IsSelecting => callback != null;
    // Fires immediately whenever a target is selected/deselected (before Confirm).
    public event Action<List<BattleUnit>> OnSelectionChanged;

    private void NotifySelectionChanged()
    {
        OnSelectionChanged?.Invoke(new List<BattleUnit>(selected));
    }

    private void Awake()
    {
        if (selectionHintPanel != null) selectionHintPanel.SetActive(false);
        if (confirmMultiTargetButton != null) confirmMultiTargetButton.onClick.AddListener(Confirm);
        if (cancelButton != null) cancelButton.onClick.AddListener(Cancel);
    }
    public void Begin(List<BattleUnit> available, int maximum, Action<List<BattleUnit>> onSelected)
    {
        eligible.Clear(); selected.Clear();
        foreach (BattleUnit unit in available) if (unit != null && unit.IsAlive) eligible.Add(unit);
        maxTargets = Mathf.Max(1, maximum); callback = onSelected;
        NotifySelectionChanged();
        if (battleCamera == null) battleCamera = Camera.main;
        if (selectionHintPanel != null) selectionHintPanel.SetActive(true);
        if (confirmMultiTargetButton != null) confirmMultiTargetButton.gameObject.SetActive(maxTargets > 1);
    }
    private void Update()
    {
        if (!IsSelecting || !Input.GetMouseButtonDown(0) || battleCamera == null) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        Ray ray = battleCamera.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f, ~0, QueryTriggerInteraction.Collide)) return;
        BattleUnit clicked = hit.collider.GetComponentInParent<BattleUnit>();
        if (clicked == null || !eligible.Contains(clicked) || !clicked.IsAlive) return;
        if (maxTargets == 1) { selected.Add(clicked); NotifySelectionChanged(); Confirm(); return; }
        if (selected.Contains(clicked)) selected.Remove(clicked);
        else if (selected.Count < maxTargets) selected.Add(clicked);
        NotifySelectionChanged();
        Debug.Log($"Targets selected: {selected.Count}/{maxTargets}", this);
    }
    public void Confirm()
    {
        if (callback == null || selected.Count == 0) return;
        Action<List<BattleUnit>> done = callback;
        List<BattleUnit> result = new List<BattleUnit>(selected);
        Close(); done(result);
    }
    public void Cancel() { Action<List<BattleUnit>> done = callback; Close(); done?.Invoke(null); }
    public void Close()
    {
        callback = null; eligible.Clear(); selected.Clear();
        if (selectionHintPanel != null) selectionHintPanel.SetActive(false);
    }
}
