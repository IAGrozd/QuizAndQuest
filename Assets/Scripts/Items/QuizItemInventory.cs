using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using UnityEngine;

// Persistent inventory + exactly four equipped *copies* (each is a distinct slot).
// A copy is consumed the first time any of its battle charges is used; unused copies survive.
public sealed class QuizItemInventory : MonoBehaviour
{
    public const int SlotCount = 4;
    public static QuizItemInventory Instance { get; private set; }

    [Header("Testing (grant once per save)")]
    [SerializeField] private bool giveTestItems = true;
    [SerializeField, Min(1)] private int testItemCount = 5;

    // Stored in QuizQuestItems.xml so scene changes and restarts never grant again.
    private bool testItemsGranted;
    private readonly Dictionary<string, int> owned = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly string[] equipped = new string[SlotCount];
    public event Action Changed;
    private QuizItemCatalog catalog;
    private bool loaded;
    private string lastChest, lastChestItem;
    private string SavePath { get; set; }
    private bool readFailed;
    public QuizItemCatalog Catalog => catalog;
    public string EquippedAt(int slot) => slot >= 0 && slot < SlotCount ? equipped[slot] : null;
    public int Owned(string id) => owned.TryGetValue(id, out int n) ? n : 0;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        SavePath = Path.Combine(Application.persistentDataPath, "QuizQuestItems.xml");
        DontDestroyOnLoad(gameObject);
        catalog = GetComponent<QuizItemCatalog>();
        if (catalog == null) catalog = gameObject.AddComponent<QuizItemCatalog>();
    }
    private void Start() { if (!loaded) Load(); }

    public void Load()
    {
        if (loaded) return;
        loaded = true;
        owned.Clear(); Array.Clear(equipped, 0, equipped.Length);
        testItemsGranted = false;
        if (!File.Exists(SavePath))
        {
            // Keep the original one-copy starter behavior for non-test saves.
            if (!giveTestItems)
            {
                foreach (var item in catalog.All)
                    if (item.UnlockedByDefault) owned[item.Id] = 1;
            }
            TryGrantTestItems();
            Save();
            return;
        }
        try
        {
            XmlDocument doc = new XmlDocument(); doc.Load(SavePath);
            lastChest = doc.DocumentElement.GetAttribute("LastChest");
            lastChestItem = doc.DocumentElement.GetAttribute("LastChestItem");
            testItemsGranted = string.Equals(
                doc.DocumentElement?.GetAttribute("TestItemsGranted"),
                "true", StringComparison.OrdinalIgnoreCase);
            foreach (XmlNode node in doc.SelectNodes("/ItemSave/Owned/Item"))
            {
                string id = node.Attributes?["Id"]?.Value;
                if (catalog.Find(id) != null && int.TryParse(node.Attributes?["Quantity"]?.Value, out int qty))
                    owned[id] = Mathf.Max(0, qty);
            }
            foreach (XmlNode node in doc.SelectNodes("/ItemSave/Equipped/Slot"))
            {
                if (!int.TryParse(node.Attributes?["Index"]?.Value, out int slot)) continue;
                string id = node.Attributes?["ItemId"]?.Value;
                if (slot >= 0 && slot < SlotCount && catalog.Find(id) != null) equipped[slot] = id;
            }
            ValidateEquipped();
        }
        catch (Exception ex)
        {
            Debug.LogError("Item save load failed: " + ex.Message, this);
            readFailed = true;
            // Do not overwrite an unreadable save file with test data.
            Changed?.Invoke();
            return;
        }

        if (TryGrantTestItems()) Save();
        else Changed?.Invoke();
    }
    // Returns true only if a fresh, one-time test grant actually happened.
    private bool TryGrantTestItems()
    {
        if (!giveTestItems || testItemsGranted) return false;

        int count = Mathf.Max(1, testItemCount);
        int itemTypes = 0;
        foreach (var item in catalog.All)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) continue;
            owned[item.Id] = Owned(item.Id) + count;
            itemTypes++;
        }
        if (itemTypes == 0)
        {
            Debug.LogWarning("Test items were not granted: the item catalog is empty.", this);
            return false;
        }

        testItemsGranted = true;
        Debug.Log($"One-time test grant: +{count} copies of each of {itemTypes} items.", this);
        return true;
    }

    private void EnsureLoaded() { if (!loaded) Load(); }
    private void ValidateEquipped()
    {
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < SlotCount; i++)
        {
            string id = equipped[i];
            if (string.IsNullOrEmpty(id)) continue;
            used.TryGetValue(id, out int already);
            if (already >= Owned(id)) equipped[i] = null;
            else used[id] = already + 1;
        }
    }
    public bool Equip(int slot, string id)
    {
        EnsureLoaded();
        if (slot < 0 || slot >= SlotCount || catalog.Find(id) == null) return false;
        int reserved = 0;
        for (int i = 0; i < SlotCount; i++) if (i != slot && equipped[i] == id) reserved++;
        if (Owned(id) <= reserved) return false;
        equipped[slot] = id;
        GameSounds.Play(GameSounds.Bank?.Equip);
        Save(); return true;
    }
    public void Unequip(int slot)
    {
        EnsureLoaded();
        if (slot < 0 || slot >= SlotCount) return;
        if (!string.IsNullOrEmpty(equipped[slot])) GameSounds.Play(GameSounds.Bank?.Unequip);
        equipped[slot] = null; Save();
    }
    // A wallet save may be retried after the inventory file was committed.
    public List<QuizItemCatalog.Item> GrantChestItems(string chestId)
    {
        EnsureLoaded();
        if (readFailed || string.IsNullOrEmpty(chestId) || catalog.All.Count == 0) return null;
        var drops = new List<QuizItemCatalog.Item>();
        if (lastChest == chestId)
        {
            // A legacy receipt contains a single ID.
            foreach (string id in lastChestItem.Split('|'))
            {
                var saved = catalog.Find(id);
                if (saved == null) return null;
                drops.Add(saved);
            }
            return drops;
        }
        string oldChest = lastChest, oldItem = lastChestItem;
        int count = UnityEngine.Random.Range(1, 5);
        for (int i = 0; i < count; i++)
        {
            var item = catalog.All[UnityEngine.Random.Range(0, catalog.All.Count)];
            drops.Add(item);
            owned[item.Id] = Owned(item.Id) + 1;
        }
        lastChest = chestId;
        lastChestItem = string.Join("|", drops.ConvertAll(drop => drop.Id));
        if (TrySave()) return drops;
        foreach (var drop in drops) owned[drop.Id]--;
        lastChest = oldChest;
        lastChestItem = oldItem;
        return null;
    }
    // One equipment copy is consumed, not one charge. The battle keeps its remaining charges.
    public bool ConsumeEquippedCopy(int slot, string expectedId)
    {
        EnsureLoaded();
        if (EquippedAt(slot) != expectedId || Owned(expectedId) < 1) return false;
        owned[expectedId]--;
        equipped[slot] = null;
        Save(); return true;
    }
    public void Save() => TrySave();

#if UNITY_EDITOR
    internal void RefillForTesting()
    {
        EnsureLoaded();
        foreach (var item in catalog.All)
            owned[item.Id] = Mathf.Max(99, Owned(item.Id));
        Changed?.Invoke();
    }
#endif

    private bool TrySave()
    {
#if UNITY_EDITOR
        if (GameManager.Instance && GameManager.Instance.Progress && GameManager.Instance.Progress.TestAccess)
        {
            Changed?.Invoke();
            return true;
        }
#endif
        if (!loaded || readFailed) return false;
        try
        {
            XmlDocument doc = new XmlDocument(); XmlElement root = doc.CreateElement("ItemSave");
            root.SetAttribute("Version", "1");
            root.SetAttribute("LastChest", lastChest ?? "");
            root.SetAttribute("LastChestItem", lastChestItem ?? "");
            root.SetAttribute("TestItemsGranted", testItemsGranted ? "true" : "false");
            doc.AppendChild(root);
            XmlElement items = doc.CreateElement("Owned"); root.AppendChild(items);
            foreach (var entry in owned)
            {
                XmlElement item = doc.CreateElement("Item"); item.SetAttribute("Id", entry.Key);
                item.SetAttribute("Quantity", entry.Value.ToString()); items.AppendChild(item);
            }
            XmlElement slots = doc.CreateElement("Equipped"); root.AppendChild(slots);
            for (int i = 0; i < SlotCount; i++)
            {
                if (string.IsNullOrEmpty(equipped[i])) continue;
                XmlElement s = doc.CreateElement("Slot"); s.SetAttribute("Index", i.ToString());
                s.SetAttribute("ItemId", equipped[i]); slots.AppendChild(s);
            }
            string temp = SavePath + ".tmp";
            // Match the wallet retry window for brief Windows file locks.
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    doc.Save(temp);
                    if (File.Exists(SavePath)) File.Replace(temp, SavePath, null);
                    else File.Move(temp, SavePath);
                    break;
                }
                catch (IOException) when (attempt < 4)
                {
                    System.Threading.Thread.Sleep(5 << attempt);
                }
            }
        }
        catch (Exception ex) { Debug.LogError("Item save failed: " + ex.Message, this); return false; }
        Changed?.Invoke();
        return true;
    }
}
