
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class StageEnemySetup
{
    public int StageId = 1;

    [Header("Enemy Spawn Layouts")]
    public EnemySpawnLayouts SpawnLayouts;

    [Header("Enemies In Spawn Order")]
    public GameObject[] EnemyPrefabs;
}

public class StageEnemySpawner : MonoBehaviour
{
    [Header("Temporary Inspector Configuration")]
    [SerializeField] private StageEnemySetup[] stages;

    [Header("Spawned Enemies Parent")]
    [SerializeField] private Transform enemiesParent;

    private readonly HashSet<GameObject> aliveEnemies =
        new HashSet<GameObject>();

    // Preserve which scene spawn point produced each runtime enemy.
    private readonly Dictionary<GameObject, Transform> enemySpawnPoints = new Dictionary<GameObject, Transform>();

    public Transform GetSpawnPointForEnemy(GameObject enemy)
    {
        if (enemy == null) return null;
        return enemySpawnPoints.TryGetValue(enemy, out Transform point) ? point : null;
    }

    private int activeStageId = -1;
    public SampledBossSpells LastDefeatedBoss { get; private set; }
    private bool stageCleared;

    public event Action<int> OnStageEnemiesDefeated;

    public int RemainingEnemies => aliveEnemies.Count;

    public GameObject[] GetAliveEnemies()
    {
        var result = new List<GameObject>();
        foreach (GameObject enemy in aliveEnemies)
            if (enemy != null) result.Add(enemy);
        result.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return result.ToArray();
    }

    public bool SpawnStage(int stageId)
    {
        StageEnemySetup setup = Array.Find(
            stages, stage => stage != null &&
                             stage.StageId == stageId
        );

        if (setup == null)
        {
            Debug.LogError($"Enemy setup missing for Stage {stageId}!");
            return false;
        }

        int count = setup.EnemyPrefabs != null
            ? setup.EnemyPrefabs.Length
            : 0;

        if (count < 1 || count > 4)
        {
            Debug.LogError(
                $"Stage {stageId}: enemy count must be 1-4!"
            );
            return false;
        }

        if (setup.SpawnLayouts == null)
        {
            Debug.LogError(
                $"Stage {stageId}: EnemySpawnLayouts missing!"
            );
            return false;
        }

        EnemySpawnLayout selectedLayout =
            setup.SpawnLayouts.GetLayout(count);

        if (selectedLayout == null)
        {
            Debug.LogError(
                $"Stage {stageId}: Layout_{count} missing!"
            );
            return false;
        }

        if (selectedLayout.Capacity != count)
        {
            Debug.LogError(
                $"Stage {stageId}: Layout must have {count} spawn points!"
            );
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            if (setup.EnemyPrefabs[i] == null ||
                selectedLayout.GetSpawnPoint(i) == null)
            {
                Debug.LogError(
                    $"Stage {stageId}: Missing prefab or spawn point {i + 1}!"
                );
                return false;
            }
        }

        ClearCurrentEnemies();

        activeStageId = stageId;
        stageCleared = false;


        // Disable layouts for all stages.
        foreach (StageEnemySetup stage in stages)
        {
            if (stage?.SpawnLayouts != null)
                stage.SpawnLayouts.ActivateLayout(0);
        }

        // Enable only the selected layout.
        setup.SpawnLayouts.ActivateLayout(count);

        for (int i = 0; i < count; i++)
        {
            Transform point = selectedLayout.GetSpawnPoint(i);

            GameObject enemy = Instantiate(
                setup.EnemyPrefabs[i],
                point.position,
                point.rotation,
                enemiesParent
            );

            enemy.name =
                $"Stage_{stageId}_Enemy_{i + 1}";
            var identity = enemy.GetComponent<BattleSpawnIdentity>();
            if (identity == null) identity = enemy.AddComponent<BattleSpawnIdentity>();
            identity.SetPrefabName(setup.EnemyPrefabs[i].name);
            if (enemy.TryGetComponent<BossCombat>(out var boss))
            {
                enemy.transform.localScale *= 1.28f;
                SynergyBeams.CreateBossAura(boss);
            }

            aliveEnemies.Add(enemy);
            enemySpawnPoints[enemy] = point;
        }

        Debug.Log($"Stage {stageId}: Spawned {count} enemies.");
        return true;
    }

    public void ReportEnemyDefeated(GameObject enemy)
    {
        if (enemy == null || !aliveEnemies.Remove(enemy))
            return;

        enemySpawnPoints.Remove(enemy);
        Debug.Log($"Enemies remaining: {aliveEnemies.Count}");

        if (aliveEnemies.Count == 0 && !stageCleared)
        {
            LastDefeatedBoss = enemy.GetComponent<SampledBossSpells>();
            stageCleared = true;
            OnStageEnemiesDefeated?.Invoke(activeStageId);
        }
    }

    public void ClearCurrentEnemies()
    {
        foreach (GameObject enemy in aliveEnemies)
        {
            if (enemy != null)
                Destroy(enemy);
        }

        aliveEnemies.Clear();
        enemySpawnPoints.Clear();
        activeStageId = -1;
        LastDefeatedBoss = null;
        stageCleared = false;
    }

    public void SetStageConfiguration(StageEnemySetup[] configuration)
    {
        stages = configuration;
    }
}
