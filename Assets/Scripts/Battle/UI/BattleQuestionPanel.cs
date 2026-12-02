using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleQuestionPanel : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private TMP_Text instructionsText;
    [SerializeField] private Button[] optionButtons = new Button[4];
    [SerializeField] private TMP_Text[] optionLabels = new TMP_Text[4];
    [SerializeField] private TMP_InputField textInput;
    [SerializeField] private Button trueButton;
    [SerializeField] private Button falseButton;
    [SerializeField] private Button confirmButton;
    private BattleQuestionBank.Question current;
    private Action<bool> completed;
    private readonly HashSet<int> selected = new HashSet<int>();
    private readonly List<int> shuffled = new List<int>();
    public bool IsOpen => current != null;

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        for (int i = 0; i < optionButtons.Length; i++)
        {
            int displayIndex = i;
            if (optionButtons[i] != null) optionButtons[i].onClick.AddListener(() => SelectOption(displayIndex));
        }
        if (trueButton != null) trueButton.onClick.AddListener(() => SubmitText("true"));
        if (falseButton != null) falseButton.onClick.AddListener(() => SubmitText("false"));
        if (confirmButton != null) confirmButton.onClick.AddListener(Confirm);
    }

    public void Show(BattleQuestionBank.Question question, Action<bool> callback)
    {
        if (question == null) { callback?.Invoke(false); return; }
        current = question; completed = callback; selected.Clear(); shuffled.Clear();
        if (panel != null) panel.SetActive(true);
        if (promptText != null) promptText.text = question.Prompt;
        bool choices = question.Kind == "SingleChoice4" || question.Kind == "MultipleChoice";
        bool tf = question.Kind == "TrueFalse";
        bool typing = question.Kind == "NumericRange" || question.Kind == "ShortAnswerWord";
        for (int i = 0; i < question.Options.Count; i++) shuffled.Add(i);
        for (int i = shuffled.Count - 1; i > 0; i--)
        { int j = UnityEngine.Random.Range(0, i + 1); int t = shuffled[i]; shuffled[i] = shuffled[j]; shuffled[j] = t; }
        for (int i = 0; i < optionButtons.Length; i++)
        {
            bool visible = choices && i < shuffled.Count;
            if (optionButtons[i] != null) optionButtons[i].gameObject.SetActive(visible);
            if (visible && i < optionLabels.Length && optionLabels[i] != null)
                optionLabels[i].text = question.Options[shuffled[i]];
        }
        if (textInput != null) { textInput.gameObject.SetActive(typing); textInput.text = ""; }
        if (trueButton != null) trueButton.gameObject.SetActive(tf);
        if (falseButton != null) falseButton.gameObject.SetActive(tf);
        if (confirmButton != null) confirmButton.gameObject.SetActive(typing || question.Kind == "MultipleChoice");
        if (instructionsText != null) instructionsText.text = question.Kind == "MultipleChoice"
            ? "Select all correct answers, then Confirm" : typing ? "Type your answer, then Confirm" : "Choose an answer";
        RefreshMultiChoiceVisual();
    }

    private void SelectOption(int displayIndex)
    {
        if (current == null || displayIndex >= shuffled.Count) return;
        int originalIndex = shuffled[displayIndex];
        if (current.Kind != "MultipleChoice")
        { selected.Clear(); selected.Add(originalIndex); Finish(current.Check(selected, "")); return; }
        if (!selected.Add(originalIndex)) selected.Remove(originalIndex);
        RefreshMultiChoiceVisual();
    }

    private void RefreshMultiChoiceVisual()
    {
        for (int i = 0; i < optionButtons.Length && i < shuffled.Count; i++)
        {
            if (optionButtons[i] == null) continue;
            ColorBlock colors = optionButtons[i].colors;
            colors.normalColor = selected.Contains(shuffled[i]) ? new Color(.65f, .9f, 1f) : Color.white;
            optionButtons[i].colors = colors;
        }
    }

    public void Confirm()
    {
        if (current == null) return;
        string answer = textInput != null ? textInput.text : "";
        if (current.Kind == "MultipleChoice") Finish(current.Check(selected, ""));
        else if (current.Kind == "NumericRange" || current.Kind == "ShortAnswerWord") SubmitText(answer);
    }
    private void SubmitText(string value) { if (current != null) Finish(current.Check(selected, value)); }
    private void Finish(bool correct)
    {
        Action<bool> callback = completed; completed = null; current = null;
        if (panel != null) panel.SetActive(false);
        callback?.Invoke(correct);
    }
    public void CloseWithoutResult() { completed = null; current = null; if (panel != null) panel.SetActive(false); }
}
