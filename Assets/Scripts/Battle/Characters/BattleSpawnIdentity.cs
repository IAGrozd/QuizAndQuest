using UnityEngine;
// Preserves the prefab ID when StageEnemySpawner renames instantiated enemies.
public class BattleSpawnIdentity : MonoBehaviour
{
    public string PrefabName { get; private set; }
    public void SetPrefabName(string value) => PrefabName = value;
}
