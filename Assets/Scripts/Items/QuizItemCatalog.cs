using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using UnityEngine;

// Read-only game definitions. Add new items in Items.xml.xml; no hardcoded costs/charges.
public sealed class QuizItemCatalog : MonoBehaviour
{
    [Serializable]
    public sealed class Item
    {
        public string Id, Category, Timing, Effect;
        public bool UnlockedByDefault;
        public int ManaCost, ChargesPerBattle, MaxPerQuestion, MinEnemiesRequired;
        public float Value;
        public string DisplayName => Id.Replace("Item_", "").Replace('_', ' ');
        public Sprite Icon { get; internal set; }
    }

    [SerializeField] private TextAsset itemsXml;
    private readonly List<Item> all = new List<Item>();
    public IReadOnlyList<Item> All => all;
    public Item Find(string id) => all.Find(item => item.Id == id);

    private void Awake()
    {
        if (itemsXml == null) itemsXml = Resources.Load<TextAsset>("Items/XML/Items.xml");
        if (itemsXml == null) { Debug.LogError("Items XML missing: assign Resources/Items/XML/Items.xml.xml.", this); return; }
        try
        {
            XDocument doc = XDocument.Parse(itemsXml.text);
            foreach (XElement element in doc.Root.Elements("Item"))
            {
                XElement usage = element.Element("Usage");
                XElement effect = element.Element("Effect");
                if (usage == null || effect == null) continue;
                Item item = new Item
                {
                    Id = (string)element.Attribute("Id"),
                    UnlockedByDefault = (bool?)element.Attribute("UnlockedByDefault") ?? false,
                    Category = (string)element.Element("Category") ?? "",
                    Timing = (string)element.Element("Timing") ?? "",
                    Effect = (string)effect.Attribute("Type") ?? "",
                    ManaCost = (int?)usage.Attribute("ManaCost") ?? 0,
                    ChargesPerBattle = (int?)usage.Attribute("ChargesPerBattle") ?? 1,
                    MaxPerQuestion = (int?)usage.Attribute("MaxPerQuestion") ?? 1,
                    MinEnemiesRequired = (int?)usage.Attribute("MinEnemiesRequired") ?? 0,
                    Value = float.Parse((string)effect.Attribute("Value") ?? "1", CultureInfo.InvariantCulture)
                };
                if (string.IsNullOrEmpty(item.Id) || Find(item.Id) != null) throw new Exception("Repeated/empty item ID: " + item.Id);
                item.Icon = Resources.Load<Sprite>("Items/Icons/" + item.Id);
                all.Add(item);
            }
            Debug.Log("QuizItemCatalog loaded " + all.Count + " items.", this);
        }
        catch (Exception ex) { Debug.LogError("Items XML error: " + ex, this); all.Clear(); }
    }
}
