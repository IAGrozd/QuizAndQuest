using System.Collections.Generic;
using System.Xml;
using UnityEngine;

public sealed partial class LevelProgressSystem
{
    readonly Dictionary<string, int[]> attempts = new Dictionary<string, int[]>();

    public int AttemptCount(string id, bool correct) =>
        attempts.TryGetValue(id, out var counts) ? counts[correct ? 1 : 0] : 0;

    public void RecordAnswer(string id, bool correct)
    {
        if (!IsReady || string.IsNullOrEmpty(id)) return;
        if (!attempts.TryGetValue(id, out var counts)) attempts.Add(id, counts = new int[2]);
        counts[correct ? 1 : 0]++;
        if (!TrySaveProgress()) Debug.LogWarning("Question history will retry on the next save.");
    }

    void ReadHistory(XmlElement root)
    {
        attempts.Clear();
        foreach (XmlElement entry in root.SelectNodes("Questions/Attempt"))
        {
            string id = entry.GetAttribute("Id");
            if (string.IsNullOrEmpty(id)) continue;
            int.TryParse(entry.GetAttribute("Wrong"), out int wrong);
            int.TryParse(entry.GetAttribute("Right"), out int right);
            attempts[id] = new[] { Mathf.Max(0, wrong), Mathf.Max(0, right) };
        }
    }

    void WriteHistory(XmlElement root)
    {
        var node = root.OwnerDocument.CreateElement("Questions");
        root.AppendChild(node);
        foreach (var pair in attempts)
        {
            var entry = root.OwnerDocument.CreateElement("Attempt");
            entry.SetAttribute("Id", pair.Key);
            entry.SetAttribute("Wrong", pair.Value[0].ToString());
            entry.SetAttribute("Right", pair.Value[1].ToString());
            node.AppendChild(entry);
        }
    }
}
