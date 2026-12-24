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
        public string Id, Knowledge, Kind, Prompt, Explanation;
        public int Difficulty;
        public List<string> Options = new List<string>();
        public List<bool> Correct = new List<bool>();
        public bool TrueFalseValue;
        public double MinValue, MaxValue;
        public bool Inclusive = true;
        public string Expected;
        public bool CaseSensitive;

        public string Answer()
        {
            if (Kind == "TrueFalse") return TrueFalseValue ? "True" : "False";
            if (Kind == "ShortAnswerWord") return Expected;
            if (Kind == "NumericRange")
            {
                string min = MinValue.ToString(CultureInfo.InvariantCulture);
                if (MinValue == MaxValue) return min;
                string max = MaxValue.ToString(CultureInfo.InvariantCulture);
                return Inclusive ? min + " to " + max : min + " < x < " + max;
            }
            return string.Join(", ", Options.Where((option,i) => Correct[i]));
        }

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
        questions.AddRange(Parse(questionXmlFiles));
        Debug.Log($"BattleQuestionBank: {questions.Count} loaded questions", this);
    }

    public static List<Question> Parse(IEnumerable<TextAsset> files)
    {
        var result = new List<Question>();
        foreach (TextAsset asset in files)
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
                        Explanation = (string)element.Element("Explanation"),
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
                    result.Add(q);
                }
            }
            catch (Exception ex) { Debug.LogError($"Question XML '{asset.name}' invalid: {ex.Message}", asset); }
        }
        return result;
    }

    // Heroes.xml uses display-area names while question XML uses short bank names.
    // Normalize only known aliases; NEVER substitute English as a fallback.
    public static string CanonicalKnowledge(string knowledge)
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

    // Level 1: D1 only. Levels 2-5: 80% current level, 20% previous.
    // Never reselect an already-used question while an eligible unused question remains.
    public Question DrawForLevel(string knowledge, int level)
    {
        int currentDifficulty = Mathf.Clamp(level, 1, 5);
        int previousDifficulty = Mathf.Max(1, currentDifficulty - 1);

        List<Question> eligibleQuestions = questions.Where(q =>
            KnowledgeMatches(q.Knowledge, knowledge) &&
            (q.Difficulty == currentDifficulty || q.Difficulty == previousDifficulty)).ToList();

        if (eligibleQuestions.Count == 0)
        {
            Debug.LogWarning($"BattleQuestionBank: No questions for '{knowledge}' at difficulty {currentDifficulty} or {previousDifficulty}.", this);
            return null;
        }

        List<Question> unused = eligibleQuestions.Where(q => !recentlyUsed.Contains(q.Id)).ToList();
        if (unused.Count == 0)
        {
            // The entire eligible pool has been seen; start a fresh cycle.
            foreach (Question q in eligibleQuestions) recentlyUsed.Remove(q.Id);
            unused = eligibleQuestions;
        }

        List<Question> current = unused.Where(q => q.Difficulty == currentDifficulty).ToList();
        List<Question> previous = unused.Where(q => q.Difficulty == previousDifficulty &&
            q.Difficulty != currentDifficulty).ToList();

        // The 80/20 split applies when both pools still contain unused questions.
        // If one is empty, use the other rather than repeating an earlier question.
        bool chooseCurrent = previous.Count == 0 ||
            (current.Count > 0 && UnityEngine.Random.value < 0.8f);
        List<Question> chosenPool = chooseCurrent ? current : previous;
        Question selected = chosenPool[UnityEngine.Random.Range(0, chosenPool.Count)];
        recentlyUsed.Add(selected.Id);
        return selected;
    }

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
