using System;
using System.Collections.Generic;
using System.Xml.Serialization;

[Serializable]
public class HeroDefinition
{
    [XmlAttribute("id")] public string Id;
    public string Name;
    public string ClassId;
    public string KnowledgeId;
    public int MaxHP;
    public int Damage;
    [XmlArray("Abilities")]
    [XmlArrayItem("AbilityId")]
    public List<string> AbilityIds = new List<string>();
}

[XmlRoot("Heroes")]
public class HeroesDocument
{
    [XmlElement("Hero")]
    public List<HeroDefinition> Heroes = new List<HeroDefinition>();
}
