using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;

public class BattleQuestionBank : MonoBehaviour
{
    [Serializable]
    public class Question
    {
        public string Id, Knowledge, Kind, Prompt;
        public int Difficulty;
        public List<string> Options = new List<string>();
        public List<bool> Correct = new List<bool>();
        public bool TrueFalseValue;
        public double MinValue, MaxValue;
        public bool Inclusive = true;
        public string Expected;
        public bool CaseSensitive;

        public bool Check(IReadOnlyCollection<int> choices, string typed)
        {
            if (Kind == "SingleChoice4" || Kind == "MultipleChoice")
            {
                for (int i = 0; i < Correct.Count; i++)
                    if (Correct[i] != choices.Contains(i)) return false;
                return true;
            }
            if (Kind == "TrueFalse") return bool.TryParse(typed, out bool value) && value == TrueFalseValue;
            if (Kind == "NumericRange")
            {
                if (!double.TryParse((typed ?? "").Trim().Replace(',', '.'), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double number)) return false;
                return Inclusive ? number >= MinValue && number <= MaxValue : number > MinValue && number < MaxValue;
            }
            return string.Equals((typed ?? "").Trim(), (Expected ?? "").Trim(),
                CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        }
    }

    [Header("XML question banks (English first, add more later)")]
    [SerializeField] private TextAsset[] questionXmlFiles;
    private readonly List<Question> questions = new List<Question>();
    private readonly HashSet<string> recentlyUsed = new HashSet<string>();
    public int Count => questions.Count;

    private void Awake()
    {
        foreach (TextAsset asset in questionXmlFiles)
        {
            if (asset == null) continue;
            try
            {
                XDocument doc = XDocument.Parse(asset.text);
                foreach (XElement element in doc.Root.Elements("Question"))
                {
                    var q = new Question
                    {
                        Id = (string)element.Attribute("Id"),
                        Knowledge = (string)element.Attribute("Knowledge"),
                        Kind = (string)element.Attribute("Kind"),
                        Difficulty = (int?)element.Attribute("Difficulty") ?? 1,
                        Prompt = (string)element.Element("Prompt") ?? ""
                    };
                    if (q.Kind == "SingleChoice4" || q.Kind == "MultipleChoice")
                        foreach (XElement option in element.Element("Options")?.Elements("Option") ?? Enumerable.Empty<XElement>())
                        { q.Options.Add(option.Value); q.Correct.Add((bool?)option.Attribute("IsCorrect") ?? false); }
                    else if (q.Kind == "TrueFalse")
                        q.TrueFalseValue = (bool?)element.Element("TrueFalseAnswer")?.Attribute("Value") ?? false;
                    else if (q.Kind == "NumericRange")
                    {
                        XElement range = element.Element("RangeAnswer");
                        q.MinValue = (double?)range?.Attribute("MinValue") ?? 0;
                        q.MaxValue = (double?)range?.Attribute("MaxValue") ?? 0;
                        q.Inclusive = (bool?)range?.Attribute("Inclusive") ?? true;
                    }
                    else if (q.Kind == "ShortAnswerWord")
                    {
                        q.Expected = (string)element.Element("ShortAnswer")?.Attribute("Expected");
                        q.CaseSensitive = (bool?)element.Element("ShortAnswer")?.Attribute("CaseSensitive") ?? false;
                    }
                    else continue;
                    questions.Add(q);
                }
            }
            catch (Exception ex) { Debug.LogError($"Question XML '{asset.name}' invalid: {ex.Message}", this); }
        }
        Debug.Log($"BattleQuestionBank: {questions.Count} loaded questions", this);
    }

    // Heroes.xml uses display-area names while question XML uses short bank names.
    // Normalize only known aliases; NEVER substitute English as a fallback.
    private static string CanonicalKnowledge(string knowledge)
    {
        string value = (knowledge ?? "").Trim();
        if (value.Equals("Sport", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Sports", StringComparison.OrdinalIgnoreCase)) return "Sports";
        if (value.Equals("Art & Culture", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Art", StringComparison.OrdinalIgnoreCase)) return "Art";
        if (value.Equals("Logic & Critical Thinking", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Logic", StringComparison.OrdinalIgnoreCase)) return "Logic";
        return value;
    }

    private static bool KnowledgeMatches(string questionKnowledge, string requestedKnowledge) =>
        string.Equals(CanonicalKnowledge(questionKnowledge), CanonicalKnowledge(requestedKnowledge),
            StringComparison.OrdinalIgnoreCase);

    public bool HasQuestions(string knowledge) => questions.Any(q =>
        KnowledgeMatches(q.Knowledge, knowledge));

    public Question Draw(string knowledge, int difficulty)
    {
        List<Question> matches = questions.Where(q => KnowledgeMatches(q.Knowledge, knowledge)
            && q.Difficulty == difficulty).ToList();
        if (matches.Count == 0)
            matches = questions.Where(q => KnowledgeMatches(q.Knowledge, knowledge)).ToList();
        if (matches.Count == 0) return null;
        List<Question> unused = matches.Where(q => !recentlyUsed.Contains(q.Id)).ToList();
        if (unused.Count == 0) { foreach (Question q in matches) recentlyUsed.Remove(q.Id); unused = matches; }
        Question selected = unused[UnityEngine.Random.Range(0, unused.Count)];
        recentlyUsed.Add(selected.Id);
        return selected;
    }
}
