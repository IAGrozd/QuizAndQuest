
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

    public LevelProgressSystem.LevelInfo SelectedNode { get; private set; }
    public int SelectedLevel => SelectedNode?.Battle ?? selectedLevel;

    public int SelectedMapId => SelectedNode?.MapId ?? 1;

    public void SelectLevel(LevelProgressSystem.LevelInfo node)
    {
        SelectedNode = node;
        selectedLevel = node.Battle;
    }

    [Header("Selected Heroes - In Order")]
    [SerializeField]
    private HeroSelectionSlot[] selectedHeroes = new HeroSelectionSlot[3];

    public event Action OnHeroSelectionChanged;

    private readonly string[] cachedHeroIds = new string[3];
    private readonly GameObject[] cachedPrefabs = new GameObject[3];


    [Header("Level Progress - XML Save")]
    [SerializeField] private LevelProgressSystem levelProgress;

    public LevelProgressSystem Progress => levelProgress;
#if UNITY_EDITOR
    public void UnlockAllForTesting()
    {
        if (!Application.isPlaying || this != Instance || !IsReady || !levelProgress || !levelProgress.IsReady)
            return;

        levelProgress.EnableTestAccess();
        QuizItemBootstrap.Ensure().RefillForTesting();
        foreach (var button in FindObjectsByType<LevelButtonUI>(FindObjectsSortMode.None))
            button.RefreshButton();
    }
#endif
    public bool CanUseHero(string id) => !string.IsNullOrEmpty(id) && Data != null &&
        Data.Heroes.TryGetValue(id, out var hero) && levelProgress != null && levelProgress.CanPlay(hero);

    private void Start() => ValidateParty();

    private void ValidateParty()
    {
        for (int i = selectedHeroes.Length - 1; i >= 0; i--)
            if (selectedHeroes[i].Prefab != null && !CanUseHero(selectedHeroes[i].HeroId))
                ClearSelectedHero(i);
    }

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
        QuizItemBootstrap.Ensure();
    }

    private void Update()
    {
        // Detect changes made directly in Inspector during Play Mode.
        if (HasSelectionChanged()) ValidateParty();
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

        if (!CanUseHero(heroId)) return;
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

    // The preview spawners use a compact party. Menu portraits keep their own
    // positions until removed, even when the party shifts or the menu reopens.
    private readonly string[] portraitIds = new string[3];

    public int PartyIndexForPortrait(int position)
    {
        if (position < 0 || position >= portraitIds.Length || string.IsNullOrEmpty(portraitIds[position]))
            return -1;
        return Array.IndexOf(cachedHeroIds, portraitIds[position]);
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

        for (int i = 0; i < portraitIds.Length; i++)
            if (PartyIndexForPortrait(i) < 0) portraitIds[i] = null;

        foreach (var id in cachedHeroIds)
        {
            if (string.IsNullOrEmpty(id) || Array.IndexOf(portraitIds, id) >= 0) continue;
            int free = Array.IndexOf(portraitIds, null);
            if (free >= 0) portraitIds[free] = id;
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
