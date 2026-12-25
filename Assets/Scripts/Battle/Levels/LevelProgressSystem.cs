using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using UnityEngine;

// Attach to the same persistent GameObject as GameManager.
public sealed partial class LevelProgressSystem : MonoBehaviour
{
    [Serializable]
    public class LevelInfo
    {
        public string Id;
        public string ZoneId;
        public string Kind;
        public string Requires;
        public int MainNumber;
        public string Knowledge;
        public string AreaId;
        public string ZoneFile, ZoneSchemaFile, EnemiesFile;
        public int MapId;
        public int Battle; // Local difficulty, 1–5
        public int Encounter; // Level ID inside the selected battle set
    }

    private readonly Dictionary<string, LevelInfo> levels =
        new Dictionary<string, LevelInfo>(StringComparer.Ordinal);
    private readonly HashSet<string> completed =
        new HashSet<string>(StringComparer.Ordinal);

    public string LastCompletedZoneId { get; private set; } = "english";
    public int HighestCompletedMainLevel { get; private set; }
    public bool IsReady { get; private set; }
    public string SavePath { get; private set; }

    private void Awake()
    {
        SavePath = Path.Combine(Application.persistentDataPath, "Save.xml");
        LoadCatalog();
        if (IsReady)
            LoadProgress();
    }

    private void LoadCatalog()
    {
        TextAsset asset = Resources.Load<TextAsset>("Levels/LevelPathCatalog");
        if (asset == null)
        {
            Debug.LogError("LevelProgressSystem: Assets/Data/XML/Resources/Levels/LevelPathCatalog.xml missing.", this);
            return;
        }

        try
        {
            var areas = new Dictionary<string, XmlElement>();
            var areaDoc = new XmlDocument();
            areaDoc.LoadXml(Resources.Load<TextAsset>("Areas/XML/Areas").text);
            foreach (XmlElement area in areaDoc.SelectNodes("/Areas/Area"))
                areas.Add(area.GetAttribute("Id"), area);

            XmlDocument doc = new XmlDocument();
            doc.LoadXml(asset.text);
            foreach (XmlNode zone in doc.SelectNodes("/LevelPath/Zone"))
                islandNames.Add(Attribute(zone, "Name"));
            XmlNodeList nodes = doc.SelectNodes("/LevelPath/Zone/Level");
            if (nodes == null || nodes.Count == 0)
                throw new Exception("Catalog has no levels.");

            foreach (XmlNode node in nodes)
            {
                string areaId = Attribute(node.ParentNode, "AreaId");
                if (!areas.TryGetValue(areaId, out var area))
                    throw new Exception("Unknown battle area: " + areaId);
                LevelInfo info = new LevelInfo
                {
                    Id = Attribute(node, "Id"),
                    ZoneId = Attribute(node.ParentNode, "Id"),
                    Knowledge = Attribute(node.ParentNode, "Name"),
                    AreaId = areaId,
                    MapId = int.Parse(Attribute(area["VisualTheme"], "MapId")),
                    ZoneFile = area["ZoneFile"].InnerText.Trim(),
                    ZoneSchemaFile = area["ZoneSchemaFile"].InnerText.Trim(),
                    EnemiesFile = area["EnemiesFile"].InnerText.Trim(),
                    Kind = Attribute(node, "Kind"),
                    Requires = Attribute(node, "Requires"),
                    MainNumber = 0
                };
                int.TryParse(Attribute(node, "MainNumber"), out info.MainNumber);
                // Bonus encounters can use their own stage lists at an existing difficulty.
                if (info.Kind == "Main") info.Battle = (info.MainNumber - 1) % 5 + 1;
                else int.TryParse(Attribute(node, "Battle"), out info.Battle);
                info.Encounter = node.Attributes["Encounter"] == null
                    ? info.Battle : int.Parse(Attribute(node, "Encounter"));
                if (info.Encounter < 1 || info.MapId < 1 ||
                    info.Battle < 1 || info.Battle > 5 || string.IsNullOrWhiteSpace(info.Id) ||
                    string.IsNullOrWhiteSpace(info.ZoneId) ||
                    (info.Kind != "Main" && info.Kind != "Side" && info.Kind != "MiniBoss") ||
                    (info.Kind == "Main" && info.MainNumber < 1) ||
                    levels.ContainsKey(info.Id))
                    throw new Exception("Invalid or repeated level: " + info.Id);

                levels.Add(info.Id, info);
                if (info.Kind == "Main" && !firstLevels.ContainsKey(info.ZoneId))
                    firstLevels.Add(info.ZoneId, info.Id);
            }

            foreach (LevelInfo info in levels.Values)
                if (!string.IsNullOrEmpty(info.Requires) && !levels.ContainsKey(info.Requires))
                    throw new Exception("Missing prerequisite " + info.Requires + " for " + info.Id);

            IsReady = true;
            Debug.Log($"LevelProgressSystem: Loaded {levels.Count} levels.");
        }
        catch (Exception e)
        {
            levels.Clear();
            Debug.LogError("LevelProgressSystem: Catalog error: " + e.Message, this);
        }
    }

    private static string Attribute(XmlNode node, string name)
    {
        return node?.Attributes?[name]?.Value ?? "";
    }

    private void LoadProgress()
    {
        if (!File.Exists(SavePath)) return;
        try
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(SavePath);
            if (doc.DocumentElement?.Name != "QuizQuestSave")
                throw new Exception("Unexpected save root.");

            string savedZone = Attribute(doc.DocumentElement, "LastCompletedZoneId");
            XmlNodeList nodes = doc.SelectNodes("/QuizQuestSave/Completed/Level");
            if (nodes != null)
            {
                foreach (XmlNode node in nodes)
                {
                    string id = Attribute(node, "Id");
                    if (levels.ContainsKey(id)) completed.Add(id);
                }
            }

            if (!string.IsNullOrEmpty(savedZone))
            {
                foreach (LevelInfo info in levels.Values)
                    if (info.ZoneId == savedZone)
                    {
                        LastCompletedZoneId = savedZone;
                        break;
                    }
            }
            RecalculateHighestMain();
            ReadWallet(doc.DocumentElement);
            ReadHistory(doc.DocumentElement);
        }
        catch (Exception e)
        {
            Debug.LogError("LevelProgressSystem: Could not read Save.xml: " + e.Message, this);
        }
    }

    private void RecalculateHighestMain()
    {
        HighestCompletedMainLevel = 0;
        foreach (string id in completed)
        {
            LevelInfo info = levels[id];
            if (info.Kind == "Main")
                HighestCompletedMainLevel = Mathf.Max(HighestCompletedMainLevel, info.MainNumber);
        }
    }

    public bool IsCompleted(string levelId) => completed.Contains(levelId);

#if UNITY_EDITOR
    public bool TestAccess { get; private set; }

    internal void EnableTestAccess()
    {
        TestAccess = true;
        WalletChanged?.Invoke();
    }
#else
    private bool TestAccess => false;
#endif

    public bool IsUnlocked(string levelId)
    {
        if (!IsReady || !levels.TryGetValue(levelId, out LevelInfo info)) return false;
        return TestAccess || string.IsNullOrEmpty(info.Requires) || completed.Contains(info.Requires);
    }

    public bool CanStart(string id) =>
        IsUnlocked(id) && (TestAccess || levels[id].Kind == "Main" || !completed.Contains(id));

    public bool TryGetLevel(string levelId, out LevelInfo info) =>
        levels.TryGetValue(levelId, out info);

    public bool CompleteMainLevel(int number) =>
        CompleteLevel($"main_{number:000}");

    public bool CompleteLevel(string levelId)
    {
        if (!IsUnlocked(levelId))
        {
            Debug.LogWarning("LevelProgressSystem: Locked or unknown level: " + levelId);
            return false;
        }
        if (completed.Contains(levelId)) return true;

        LevelInfo info = levels[levelId];
        string previous = LastCompletedZoneId;
        completed.Add(levelId);
        LastCompletedZoneId = info.ZoneId;
        RecalculateHighestMain();
        if (!TrySaveProgress())
        {
            LastCompletedZoneId = previous;
            completed.Remove(levelId);
            RecalculateHighestMain();
            return false;
        }
        Debug.Log($"Completed {levelId} in {info.ZoneId}.");
        return true;
    }

    public void SaveProgress() => TrySaveProgress();

    private bool TrySaveProgress()
    {
        if (TestAccess) return true;
        try
        {
            XmlDocument doc = new XmlDocument();
            XmlElement root = doc.CreateElement("QuizQuestSave");
            root.SetAttribute("Version", "1");
            root.SetAttribute("LastCompletedZoneId", LastCompletedZoneId);
            doc.AppendChild(root);
            WriteWallet(root);
            WriteHistory(root);
            XmlElement list = doc.CreateElement("Completed");
            root.AppendChild(list);

            List<string> sorted = new List<string>(completed);
            sorted.Sort(StringComparer.Ordinal);
            foreach (string id in sorted)
            {
                XmlElement level = doc.CreateElement("Level");
                level.SetAttribute("Id", id);
                list.AppendChild(level);
            }

            string temp = SavePath + ".tmp";
            // Windows may briefly lock a newly replaced file during indexing.
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    doc.Save(temp);
                    if (File.Exists(SavePath)) File.Replace(temp, SavePath, null);
                    else File.Move(temp, SavePath);
                    return true;
                }
                catch (IOException) when (attempt < 4)
                {
                    System.Threading.Thread.Sleep(5 << attempt);
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError("LevelProgressSystem: Could not save progress: " + e.Message, this);
            return false;
        }
    }

    [ContextMenu("TEST - Complete English Level 1")]
    private void TestEnglishLevel1() => CompleteMainLevel(1);

    [ContextMenu("TEST - Complete Main Levels 1 to 6")]
    private void TestFirstSixLevels()
    {
        for (int number = 1; number <= 6; number++)
            CompleteMainLevel(number);
    }

    [ContextMenu("TEST - Complete English Main 1 to 2")]
    private void TestFirstTwoLevels()
    {
        CompleteMainLevel(1);
        CompleteMainLevel(2);
    }

    [ContextMenu("TEST - Complete English Side 1")]
    private void TestEnglishSide1() => CompleteLevel("english_side_01");

    [ContextMenu("TEST - Reset Progress")]
    public void ResetProgress()
    {
        if (TestAccess) return;
        completed.Clear();
        ResetWallet();
        attempts.Clear();
        HighestCompletedMainLevel = 0;
        LastCompletedZoneId = "english";
        try
        {
            if (File.Exists(SavePath)) File.Delete(SavePath);
            // Remove legacy temporary progress so old tests cannot restore it.
            PlayerPrefs.DeleteKey("QuizQuest_LastCompletedLevel");
            PlayerPrefs.Save();
        }
        catch (Exception e)
        {
            Debug.LogError("Could not reset progress: " + e.Message, this);
        }
    }
}
