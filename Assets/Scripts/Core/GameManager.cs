
using System;
using UnityEngine;

public sealed class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public GameData Data { get; private set; }
    public GameState State { get; private set; }
    public bool IsReady { get; private set; }

    [HideInInspector]
    [SerializeField] private int selectedLevel = 1;

    public int SelectedLevel => selectedLevel;

    public int SelectedMapId => 1;

    public void SelectLevel(int level)
    {
        if (level < 1 || level > 5)
        {
            Debug.LogWarning(
                $"GameManager: Level {level} is not available yet."
            );
            return;
        }

        selectedLevel = level;

        Debug.Log(
            $"Selected Level: {selectedLevel}, Map: {SelectedMapId}"
        );
    }

    [Header("Selected Heroes - In Order")]
    [SerializeField]
    private HeroSelectionSlot[] selectedHeroes = new HeroSelectionSlot[3];

    public event Action OnHeroSelectionChanged;

    private readonly string[] cachedHeroIds = new string[3];
    private readonly GameObject[] cachedPrefabs = new GameObject[3];


    [Header("Level Progress - XML Save")]
    [SerializeField] private LevelProgressSystem levelProgress;

    public int LastCompletedLevel => levelProgress != null
        ? levelProgress.HighestCompletedMainLevel : 0;

    public bool CompleteLevel(int levelId)
    {
        if (levelProgress == null)
            levelProgress = GetComponent<LevelProgressSystem>();

        return levelProgress != null && levelProgress.CompleteMainLevel(levelId);
    }

    [ContextMenu("Reset Level Progress")]
    public void ResetLevelProgress()
    {
        if (levelProgress == null)
            levelProgress = GetComponent<LevelProgressSystem>();
        if (levelProgress != null)
            levelProgress.ResetProgress();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        EnsureHeroSlots();
        CacheSelection();
        if (levelProgress == null)
            levelProgress = GetComponent<LevelProgressSystem>();

        Initialize();
    }

    private void Update()
    {
        // Detect changes made directly in Inspector during Play Mode.
        if (HasSelectionChanged())
        {
            NotifySelectionChanged();
        }
    }

    public void Initialize()
    {
        IsReady = false;
        State = new GameState();

        try
        {
            Data = new DataManager().LoadAll();
            IsReady = true;

            Debug.Log(
                $"[Quiz & Quest] Loaded {Data.Heroes.Count} heroes " +
                $"and {Data.Enemies.Count} enemies."
            );
        }
        catch (Exception exception)
        {
            Debug.LogError(
                "[Quiz & Quest] Data initialization failed: " +
                exception
            );
        }
    }

    public HeroSelectionSlot GetSelectedHero(int slotIndex)
    {
        if (!IsValidSlot(slotIndex))
            return null;

        return selectedHeroes[slotIndex];
    }

    public void SetSelectedHero(
        int slotIndex,
        string heroId,
        GameObject prefab
    )
    {
        if (!IsValidSlot(slotIndex))
            return;

        selectedHeroes[slotIndex].HeroId = heroId;
        selectedHeroes[slotIndex].Prefab = prefab;

        NotifySelectionChanged();
    }


    public void ClearSelectedHero(int slotIndex)
    {
        if (!IsValidSlot(slotIndex))
            return;

        // Shift all following heroes one slot to the left.
        for (int i = slotIndex; i < selectedHeroes.Length - 1; i++)
        {
            selectedHeroes[i].HeroId = selectedHeroes[i + 1].HeroId;
            selectedHeroes[i].Prefab = selectedHeroes[i + 1].Prefab;
        }

        // Clear the last slot.
        selectedHeroes[selectedHeroes.Length - 1].HeroId = "";
        selectedHeroes[selectedHeroes.Length - 1].Prefab = null;

        NotifySelectionChanged();
    }


    public void SwapSelectedHeroes(int firstSlot, int secondSlot)
    {
        if (!IsValidSlot(firstSlot) || !IsValidSlot(secondSlot))
            return;

        if (firstSlot == secondSlot)
            return;

        HeroSelectionSlot temp = selectedHeroes[firstSlot];

        selectedHeroes[firstSlot] = selectedHeroes[secondSlot];
        selectedHeroes[secondSlot] = temp;

        NotifySelectionChanged();
    }

    private bool IsValidSlot(int slotIndex)
    {
        return selectedHeroes != null &&
               slotIndex >= 0 &&
               slotIndex < selectedHeroes.Length &&
               slotIndex < 3 &&
               selectedHeroes[slotIndex] != null;
    }

    private void EnsureHeroSlots()
    {
        if (selectedHeroes == null)
            selectedHeroes = new HeroSelectionSlot[3];

        if (selectedHeroes.Length != 3)
            Array.Resize(ref selectedHeroes, 3);

        for (int i = 0; i < 3; i++)
        {
            if (selectedHeroes[i] == null)
                selectedHeroes[i] = new HeroSelectionSlot();
        }
    }

    private bool HasSelectionChanged()
    {
        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot slot = GetSelectedHero(i);

            string id = slot != null ? slot.HeroId : "";
            GameObject prefab = slot != null ? slot.Prefab : null;

            if (cachedHeroIds[i] != id ||
                cachedPrefabs[i] != prefab)
            {
                return true;
            }
        }

        return false;
    }

    private void CacheSelection()
    {
        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot slot = GetSelectedHero(i);

            cachedHeroIds[i] =
                slot != null ? slot.HeroId : "";

            cachedPrefabs[i] =
                slot != null ? slot.Prefab : null;
        }
    }

    private void NotifySelectionChanged()
    {
        CacheSelection();
        OnHeroSelectionChanged?.Invoke();
    }

    [ContextMenu("Reload Game XML")]
    public void ReloadGameXml()
    {
        Initialize();
    }
}
