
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
    private int displayedCount;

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

        int visible = 0;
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

            HeroSkin.Apply(spawnedHeroes[i], selectedHeroes[i].HeroId);
            visible++;
            // Leave room above the Tank's hair during the lobby idle animation.
            if (gameManager.Data.Heroes.TryGetValue(selectedHeroes[i].HeroId, out var hero) &&
                hero.Class == "Tank")
                spawnedHeroes[i].transform.localScale *= 0.9f;

            // Only hide equipment on the lobby copy. The battle uses its own instance.
            foreach (var equipment in spawnedHeroes[i].GetComponentsInChildren<MeshFilter>(true))
            {
                var parent = equipment.transform.parent;
                if (parent && (parent.name.EndsWith(":RightHand") || parent.name.EndsWith(":LeftHand")))
                    equipment.gameObject.SetActive(false);
            }

            spawnedHeroes[i].name =
                $"Hero_Slot_{i + 1}_{selectedHeroes[i].Prefab.name}";
        }

        // A refresh rebuilds the entire party, even when only one slot changed.
        if (visible != displayedCount && gameObject.scene.name == "SampleScene")
            GameSounds.Play(visible > displayedCount ? GameSounds.Bank?.HeroSpawn : GameSounds.Bank?.HeroDespawn);
        displayedCount = visible;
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
