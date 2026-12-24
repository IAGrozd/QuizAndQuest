
using UnityEngine;

public class BattleHeroesSpawner : MonoBehaviour
{
    [Header("Battle Hero Spawn Points")]
    [SerializeField] private Transform[] spawnPoints = new Transform[3];

    [Header("Optional Parent")]
    [SerializeField] private Transform spawnedHeroesParent;

    private readonly GameObject[] spawnedHeroes = new GameObject[3];

    private bool hasSpawned = false;

    private void Start()
    {
        SpawnHeroes();
    }

    public void SpawnHeroes()
    {
        // Prevent spawning more than once per battle scene.
        if (hasSpawned)
            return;

        GameManager gameManager = GameManager.Instance;

        if (gameManager == null)
        {
            Debug.LogError(
                "BattleHeroesSpawner: GameManager not found!",
                this
            );
            return;
        }

        for (int i = 0; i < spawnedHeroes.Length; i++)
        {
            HeroSelectionSlot selectedHero =
                gameManager.GetSelectedHero(i);

            // Empty hero slots remain empty.
            if (selectedHero == null || selectedHero.Prefab == null || !gameManager.CanUseHero(selectedHero.HeroId))
                continue;

            if (spawnPoints == null ||
                i >= spawnPoints.Length ||
                spawnPoints[i] == null)
            {
                Debug.LogWarning(
                    $"BattleHeroesSpawner: Spawn Point {i + 1} is missing!",
                    this
                );
                continue;
            }

            Transform spawnPoint = spawnPoints[i];

            spawnedHeroes[i] = Instantiate(
                selectedHero.Prefab,
                spawnPoint.position,
                spawnPoint.rotation,
                spawnedHeroesParent
            );

            HeroSkin.Apply(spawnedHeroes[i], selectedHero.HeroId);
            spawnedHeroes[i].name =
                $"BattleHero_{i + 1}_{selectedHero.Prefab.name}";
        }

        hasSpawned = true;
    }

    // Return the original spawn transform for a specific hero slot.
    // Unlike the hero's current position, this stays fixed during attacks.
    public Transform GetSpawnPointForHero(int slotIndex)
    {
        if (spawnPoints == null || slotIndex < 0 || slotIndex >= spawnPoints.Length)
            return null;
        return spawnPoints[slotIndex];
    }

    public GameObject GetSpawnedHero(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= spawnedHeroes.Length)
            return null;

        return spawnedHeroes[slotIndex];
    }
}
