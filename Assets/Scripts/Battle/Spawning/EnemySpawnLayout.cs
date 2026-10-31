
using UnityEngine;

public class EnemySpawnLayout : MonoBehaviour
{
    [Header("Spawn Points")]
    [SerializeField] private Transform[] spawnPoints;

    public int Capacity =>
        spawnPoints != null ? spawnPoints.Length : 0;

    public Transform GetSpawnPoint(int index)
    {
        if (spawnPoints == null ||
            index < 0 ||
            index >= spawnPoints.Length)
            return null;

        return spawnPoints[index];
    }
}
