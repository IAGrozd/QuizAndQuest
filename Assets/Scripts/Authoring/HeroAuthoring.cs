using UnityEngine;

public sealed class HeroAuthoring : MonoBehaviour
{
    [Tooltip("Must match the ID in Heroes.xml")]
    public string heroId = "hero_001";
    public string displayName;
    public string classId;
    public string knowledgeId;
    public string avatarPath;
    [Min(1)] public int maxHP = 150;
    [Min(0)] public int damage = 25;
}