
using UnityEngine;

public class SelectedHeroesSpawner : MonoBehaviour
{
    [Header("Spawn Points - Left, Middle, Right")]
    [SerializeField]
    private Transform[] spawnPoints = new Transform[3];

    [Header("Optional Parent for Spawned Heroes")]
    [SerializeField]
    private Transform spawnedHeroesParent;

    private readonly GameObject[] spawnedHeroes = new GameObject[3];

    private GameManager gameManager;

    private void Start()
    {
        gameManager = GameManager.Instance;

        if (gameManager == null)
        {
            Debug.LogError(
                "SelectedHeroesSpawner: GameManager not found!",
                this
            );
            return;
        }

        gameManager.OnHeroSelectionChanged += RefreshHeroes;

        RefreshHeroes();
    }

    private void OnDestroy()
    {
        if (gameManager != null)
            gameManager.OnHeroSelectionChanged -= RefreshHeroes;
    }

    public void RefreshHeroes()
    {
        ClearSpawnedHeroes();

        if (gameManager == null)
            gameManager = GameManager.Instance;

        if (gameManager == null)
            return;

        // Collect selected heroes in their original order.
        HeroSelectionSlot[] selectedHeroes =
            new HeroSelectionSlot[3];

        int heroCount = 0;

        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot hero = gameManager.GetSelectedHero(i);

            if (hero == null || hero.Prefab == null)
                continue;

            selectedHeroes[heroCount] = hero;
            heroCount++;
        }

        // Determine the first visual spawn position.

        for (int i = 0; i < heroCount; i++)
        {
            int spawnIndex = (i + 1) % 3;

            if (spawnPoints == null ||
                spawnIndex >= spawnPoints.Length ||
                spawnPoints[spawnIndex] == null)
            {
                Debug.LogWarning(
                    $"Spawn Point {spawnIndex + 1} is missing!",
                    this
                );
                continue;
            }

            Transform point = spawnPoints[spawnIndex];

            spawnedHeroes[i] = Instantiate(
                selectedHeroes[i].Prefab,
                point.position,
                point.rotation,
                spawnedHeroesParent
            );

            spawnedHeroes[i].name =
                $"Hero_Slot_{i + 1}_{selectedHeroes[i].Prefab.name}";
        }
    }

    public void ClearSpawnedHeroes()
    {
        for (int i = 0; i < spawnedHeroes.Length; i++)
        {
            if (spawnedHeroes[i] != null)
            {
                Destroy(spawnedHeroes[i]);
                spawnedHeroes[i] = null;
            }
        }
    }

    public GameObject GetSpawnedHero(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= spawnedHeroes.Length)
            return null;

        return spawnedHeroes[slotIndex];
    }
}
