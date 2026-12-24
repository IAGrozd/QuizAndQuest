using System;
using System.Collections.Generic;
using System.Xml.Linq;
using UnityEngine;

// Reads the existing Ability XML and the hero-to-ability mappings; no hardcoded mana costs.
public class BattleAbilityCatalog : MonoBehaviour
{
    [SerializeField] private TextAsset abilitiesXml;
    [SerializeField] private TextAsset heroesXml;
    public int PoisonTurns { get; private set; } = 3;
    public int PoisonDamage { get; private set; } = 5;

    public sealed class Ability
    {
        public string Id;
        public string Effect;
        public string Scope;
        public int ManaCost;
        public int Duration;
        public int PowerPercent;
        public int ManaEscalationPerUse;
        public int MaxTargets;
    }

    private readonly Dictionary<string, Ability> abilities = new Dictionary<string, Ability>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> abilityByClass = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    private void Awake()
    {
        try
        {
            if (abilitiesXml != null)
                foreach (XElement element in XDocument.Parse(abilitiesXml.text).Root.Elements("Ability"))
                {
                    if ((string)element.Attribute("Id") == "Normal_UndeadPoison")
                    {
                        PoisonTurns = (int)element.Element("Duration").Attribute("Value");
                        PoisonDamage = (int)element.Element("Effect").Attribute("SecondaryValue");
                    }
                    if ((string)element.Attribute("Kind") != "SpecialAbility") continue;
                    string id = (string)element.Attribute("Id");
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    abilities[id] = new Ability
                    {
                        Id = id,
                        Effect = (string)element.Element("Effect")?.Attribute("Type"),
                        Scope = (string)element.Element("Targeting")?.Attribute("Scope"),
                        ManaCost = (int?)element.Element("Cost")?.Attribute("Mana") ?? 0,
                        Duration = (int?)element.Element("Duration")?.Attribute("Value") ?? 0,
                        PowerPercent = (int?)element.Element("Effect")?.Attribute("Value") ?? 0,
                        ManaEscalationPerUse = (int?)element.Element("Cost")?.Attribute("ManaEscalationPerUse") ?? 0,
                        MaxTargets = (int?)element.Element("Targeting")?.Attribute("MaxTargets") ?? 1
                    };
                }
            if (heroesXml != null)
                foreach (XElement hero in XDocument.Parse(heroesXml.text).Root.Elements("Hero"))
                {
                    string className = (string)hero.Element("Class");
                    string id = (string)hero.Element("SpecialAbility")?.Attribute("Id");
                    if (!string.IsNullOrWhiteSpace(className) && !string.IsNullOrWhiteSpace(id))
                        abilityByClass[className] = id;
                }
        }
        catch (Exception ex) { Debug.LogError("BattleAbilityCatalog: Invalid XML: " + ex.Message, this); }
    }

    public Ability GetForClass(string className)
    {
        if (string.IsNullOrWhiteSpace(className)) return null;
        if (!abilityByClass.TryGetValue(className.Trim(), out string id)) return null;
        abilities.TryGetValue(id, out Ability ability);
        return ability;
    }
}
