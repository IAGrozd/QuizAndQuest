using System;
using System.Collections.Generic;
using System.Xml.Serialization;

[Serializable]
public class HeroStatsData
{
    [XmlAttribute("MaxHp")] public int MaxHp;
    [XmlAttribute("AttackDamage")] public int AttackDamage;
    [XmlAttribute("SpecialManaCost")] public int SpecialManaCost;
}

[Serializable]
public class HeroDefenseData
{
    [XmlAttribute("Reaction")] public string Reaction;
    [XmlAttribute("DamageTakenPercent")] public decimal DamageTakenPercent;
    [XmlAttribute("CounterDamagePercent")] public decimal CounterDamagePercent;
    [XmlAttribute("ManaRegenOnCounter")] public int ManaRegenOnCounter;
}

[Serializable]
public class HeroSpecialAbilityData
{
    [XmlAttribute("Id")] public string Id;
    [XmlAttribute("PowerPercent")] public decimal PowerPercent;
    [XmlAttribute("DurationTurns")] public int DurationTurns;
    [XmlAttribute("MultiTargetCount")] public int MultiTargetCount = 1;
    [XmlAttribute("ManaCostEscalation")] public int ManaCostEscalation;
}

[Serializable]
public class HeroDefinition
{
    [XmlAttribute("Id")] public string Id;
    [XmlAttribute("UnlockedByDefault")] public bool UnlockedByDefault;

    public string Name;
    public string Class;
    public string Knowledge;
    public string PrefabId;
    public string Avatar;

    public HeroStatsData Stats = new HeroStatsData();
    public HeroDefenseData Defense = new HeroDefenseData();
    public HeroSpecialAbilityData SpecialAbility = new HeroSpecialAbilityData();
}

[XmlRoot("Heroes")]
public class HeroesDocument
{
    [XmlElement("Hero")]
    public List<HeroDefinition> Heroes = new List<HeroDefinition>();
}