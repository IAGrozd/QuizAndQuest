
using UnityEngine;

public class SelectedHeroesSpawner : MonoBehaviour
{
    [Header("Spawn Points - Same Order as GameManager")]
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

        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot selectedHero =
                gameManager.GetSelectedHero(i);

            if (selectedHero == null ||
                selectedHero.Prefab == null)
            {
                continue;
            }

            if (spawnPoints == null ||
                i >= spawnPoints.Length ||
                spawnPoints[i] == null)
            {
                Debug.LogWarning(
                    $"Spawn Point {i + 1} is missing!",
                    this
                );
                continue;
            }

            Transform point = spawnPoints[i];

            spawnedHeroes[i] = Instantiate(
                selectedHero.Prefab,
                point.position,
                point.rotation,
                spawnedHeroesParent
            );

            spawnedHeroes[i].name =
                $"Hero_Slot_{i + 1}_{selectedHero.Prefab.name}";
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
