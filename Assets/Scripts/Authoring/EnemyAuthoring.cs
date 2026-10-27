using UnityEngine;

public sealed class EnemyAuthoring : MonoBehaviour
{
    [Tooltip("Must match the ID in Enemies.xml")]
    public string enemyId = "enemy_001";
    public string displayName;
    public string knowledgeId;
    public string behaviorId;
    [Min(1)] public int maxHP = 100;
    [Min(0)] public int damage = 15;
    [Range(0, 1)] public float dodgeChance = 0.05f;
    [Range(0, 1)] public float counterChance = 0.02f;
}
