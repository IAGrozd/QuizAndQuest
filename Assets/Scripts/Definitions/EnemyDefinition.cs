using System;
using System.Collections.Generic;
using System.Xml.Serialization;

[Serializable]
public class EnemyDefinition
{
    [XmlAttribute("id")] public string Id;
    public string Name;
    public string KnowledgeId;
    public string BehaviorId;
    public int MaxHP;
    public int Damage;
    public float DodgeChance;
    public float CounterChance;
}

[XmlRoot("Enemies")]
public class EnemiesDocument
{
    [XmlElement("Enemy")]
    public List<EnemyDefinition> Enemies = new List<EnemyDefinition>();
}
