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
    [Header("Wrong answer review")]
    public GameObject explanationPanel;
    public TMP_Text reviewPrompt, reviewAnswer, reviewExplanation;
    public Slider reviewTimer;
    [SerializeField] private Button skipReviewButton;
    private bool skipReview;
    [Min(0.1f)] public float reviewSeconds = 5f;
    private Coroutine review;
    private BattleQuestionBank.Question current;
    private Action<bool> completed;
    private readonly HashSet<int> selected = new HashSet<int>();
    private readonly List<int> shuffled = new List<int>();
    private readonly HashSet<int> eliminated = new HashSet<int>();
    private bool revealed;
    private ColorBlock[] originalButtonColors;
    public bool IsOpen => current != null;

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (explanationPanel) explanationPanel.SetActive(false);
        if (skipReviewButton) skipReviewButton.onClick.AddListener(() =>
        {
            if (review != null && !BattlePause.BlockInput) skipReview = true;
        });
        originalButtonColors = new ColorBlock[optionButtons.Length];
        for (int i = 0; i < optionButtons.Length; i++)
            if (optionButtons[i] != null) originalButtonColors[i] = optionButtons[i].colors;
        for (int i = 0; i < optionButtons.Length; i++)
        {
            int displayIndex = i;
            if (optionButtons[i] != null) optionButtons[i].onClick.AddListener(() => SelectOption(displayIndex));
        }
        if (trueButton != null) trueButton.onClick.AddListener(() => SubmitText("true"));
        if (falseButton != null) falseButton.onClick.AddListener(() => SubmitText("false"));
        if (confirmButton != null) confirmButton.onClick.AddListener(Confirm);
    }

    private bool defenseQuestion;
    public void Show(BattleQuestionBank.Question question, Action<bool> callback, bool defense = false)
    {
        if (question == null) { callback?.Invoke(false); return; }
        CloseWithoutResult();
        GameSounds.Play(GameSounds.Bank?.Question);
        current = question; completed = callback; selected.Clear(); shuffled.Clear(); eliminated.Clear(); revealed = false;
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
            if (optionButtons[i] != null && originalButtonColors != null)
                optionButtons[i].colors = originalButtonColors[i];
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
        defenseQuestion = defense;
        QuestTutorial.Combat(defense ? "Defense quiz" : "05   /   Quiz time", question.Kind == "MultipleChoice"
            ? "Select every correct answer, then press Confirm."
            : typing ? "Type your answer, then press Confirm." : "Choose one answer. Your choice is submitted immediately.", defense);
        QuestTutorial.Point(TutorialAnswers);
        RefreshMultiChoiceVisual();
    }

    void TutorialAnswers(TutorialFocus marker)
    {
        if (!IsOpen) return;
        if (current.Kind == "MultipleChoice" && selected.Count > 0)
        {
            // Keep the remaining choices visible until the player decides to confirm.
            foreach (var option in optionButtons) marker.Mark(option);
            marker.Mark(confirmButton);
            return;
        }
        if (current.Kind == "NumericRange" || current.Kind == "ShortAnswerWord")
        {
            if (!textInput || string.IsNullOrWhiteSpace(textInput.text) || !marker.Mark(confirmButton))
                marker.Mark(textInput);
            return;
        }
        if (current.Kind == "TrueFalse")
        {
            marker.Mark(trueButton);
            marker.Mark(falseButton);
            return;
        }
        foreach (var option in optionButtons) marker.Mark(option);
    }

    public bool CanUseHint(string effect)
    {
        if (current == null) return false;
        if (effect == "HighlightCorrectAnswer") return !revealed;
        if (effect != "RemoveOneWrongAnswer" && effect != "RemoveHalfWrongAnswers") return false;
        if (current.Kind != "SingleChoice4" && current.Kind != "MultipleChoice") return false;
        for (int i = 0; i < shuffled.Count && i < optionButtons.Length; i++)
            if (optionButtons[i] != null && !eliminated.Contains(shuffled[i]) &&
                !current.Correct[shuffled[i]]) return true;
        return false;
    }

    // Called after the item controller checks Mana and commits the charge.
    public bool ApplyHint(string effect)
    {
        if (!CanUseHint(effect)) return false;
        if (effect == "HighlightCorrectAnswer")
        {
            revealed = true;
            if (current.Kind == "SingleChoice4" || current.Kind == "MultipleChoice")
            {
                for (int i = 0; i < shuffled.Count && i < optionButtons.Length; i++)
                {
                    if (optionButtons[i] == null) continue;
                    ColorBlock color = optionButtons[i].colors;
                    color.normalColor = current.Correct[shuffled[i]] ? Color.green : Color.white;
                    color.highlightedColor = color.normalColor;
                    color.selectedColor = color.normalColor;
                    optionButtons[i].colors = color;
                }
            }
            else if (instructionsText != null)
            {
                if (current.Kind == "TrueFalse") instructionsText.text = "Correct: " + current.TrueFalseValue;
                else if (current.Kind == "ShortAnswerWord") instructionsText.text = "Correct: " + current.Expected;
                else instructionsText.text = "Correct: " + current.Answer();
            }
            return true;
        }
        var wrong = new List<int>();
        for (int i = 0; i < shuffled.Count && i < optionButtons.Length; i++)
            if (optionButtons[i] != null && !eliminated.Contains(shuffled[i]) && !current.Correct[shuffled[i]])
                wrong.Add(i);
        int removeCount = effect == "RemoveOneWrongAnswer" ? 1 : Mathf.CeilToInt(wrong.Count / 2f);
        for (int n = 0; n < removeCount && wrong.Count > 0; n++)
        {
            int k = UnityEngine.Random.Range(0, wrong.Count);
            int index = wrong[k]; wrong.RemoveAt(k);
            eliminated.Add(shuffled[index]);
            selected.Remove(shuffled[index]);
            optionButtons[index].gameObject.SetActive(false);
        }
        return true;
    }

    private void SelectOption(int displayIndex)
    {
        if (current == null || displayIndex >= shuffled.Count || eliminated.Contains(shuffled[displayIndex])) return;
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
            if (current.Kind != "MultipleChoice") continue;
            int index = shuffled[i];
            bool marked = selected.Contains(index);
            var colors = originalButtonColors[i];
            colors.fadeDuration = 0;
            if (marked || revealed)
            {
                Color tint = revealed ? (current.Correct[index] ? Color.green : Color.white)
                                      : new Color(.32f, 1.65f, 1.85f);
                colors.normalColor = colors.highlightedColor = colors.selectedColor = colors.pressedColor = tint;
            }
            if (i < optionLabels.Length && optionLabels[i])
                optionLabels[i].text = (marked ? "[X]  " : "") + current.Options[index];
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
        if (current == null) return;
        QuestTutorial.HideCombat(completedAttack: !defenseQuestion, completedDefense: defenseQuestion);
        GameSounds.Play(correct ? GameSounds.Bank?.Correct : GameSounds.Bank?.Wrong);
        GameManager.Instance?.Progress?.RecordAnswer(current.Id, correct);
        var question = current;
        Action<bool> callback = completed; completed = null; current = null;
        if (panel != null) panel.SetActive(false);
        if (!correct && BattlePause.ShowExplanations && explanationPanel)
            review = StartCoroutine(Review(question, callback));
        else callback?.Invoke(correct);
    }
    private System.Collections.IEnumerator Review(BattleQuestionBank.Question question, Action<bool> callback)
    {
        reviewPrompt.text = question.Prompt;
        reviewAnswer.text = "Correct answer: " + question.Answer();
        reviewExplanation.text = question.Explanation ?? "";
        skipReview = false;
        explanationPanel.SetActive(true);
        float duration = Mathf.Max(.1f, reviewSeconds);
        for (float left = duration; left > 0; left -= Time.deltaTime)
        {
            reviewTimer.normalizedValue = left / duration;
            yield return null;
            if ((skipReview || !BattlePause.ShowExplanations) && !BattlePause.BlockInput) break;
        }
        reviewTimer.normalizedValue = 0;
        explanationPanel.SetActive(false);
        review = null;
        callback?.Invoke(false);
    }

    public void CloseWithoutResult()
    {
        if (review != null) StopCoroutine(review);
        review = null;
        completed = null;
        current = null;
        if (panel) panel.SetActive(false);
        if (explanationPanel) explanationPanel.SetActive(false);
    }
}
