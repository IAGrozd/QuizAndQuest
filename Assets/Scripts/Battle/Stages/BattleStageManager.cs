using System;
using System.Collections;
using UnityEngine;

public class BattleStageManager : MonoBehaviour
{
    public event Action<int> OnBattleStarted;
    public event Action<int> OnBattleEnded;
    public event Action<int> OnLevelCompleted;

    [Header("Stage Configuration")]
    [SerializeField] private BattleStagePoint[] stagePoints;

    [Header("Level XML Configuration")]
    [SerializeField] private ZoneLevelLoader levelLoader;

    [Header("Enemy Spawning")]
    [SerializeField] private StageEnemySpawner enemySpawner;

    [Header("Camera")]
    [SerializeField] private BattleCameraController battleCamera;
    [Min(0), SerializeField] private float finalVictoryDelay;

    [Header("Current Progress")]
    [SerializeField] private int currentStage = 0;

    private BattleStageMovement movement;
    private bool isTransitioningStage;
    private bool enemiesDefeated;
    private int stageCount;

    public int CurrentStage => currentStage;
    public bool IsInBattle { get; private set; }
    public bool IsLevelComplete { get; private set; }

    private void Awake()
    {
        movement = GetComponent<BattleStageMovement>();

        if (battleCamera == null)
            battleCamera = GetComponentInChildren<BattleCameraController>();

        if (battleCamera != null)
            battleCamera.SnapToWalkingPose();

        if (enemySpawner != null)
            enemySpawner.OnStageEnemiesDefeated += OnEnemiesDefeated;
    }

    private void Start()
    {
        currentStage = 0;
        IsInBattle = false;
        IsLevelComplete = false;
        isTransitioningStage = false;
        enemiesDefeated = false;

        // ZoneLevelLoader loads XML in Awake, before this Start.
        if (levelLoader == null || !levelLoader.IsLoaded)
        {
            Debug.LogError(
                "BattleStageManager: ZoneLevelLoader is missing or the XML level failed to load.",
                this
            );
            return;
        }

        if (enemySpawner == null || movement == null)
        {
            Debug.LogError("BattleStageManager: Enemy Spawner or BattleStageMovement is missing!", this);
            return;
        }

        stageCount = levelLoader.LoadedStageCount;
        if (stageCount < 1 || stageCount > 5)
        {
            Debug.LogError($"BattleStageManager: Invalid stage count: {stageCount}", this);
            return;
        }

        Debug.Log($"Starting Level {levelLoader.LoadedLevelId} with {stageCount} stage(s).", this);
        MoveToNextStage();
    }

    private void OnDestroy()
    {
        if (enemySpawner != null)
            enemySpawner.OnStageEnemiesDefeated -= OnEnemiesDefeated;
    }

    private void MoveToNextStage()
    {
        if (movement == null || IsLevelComplete || stageCount == 0)
            return;

        int nextStageId = currentStage + 1;

        // End according to the selected XML level, NOT the number of scene points.
        if (nextStageId > stageCount)
        {
            IsLevelComplete = true;
            GameSounds.Play(GameSounds.Bank?.Victory);
            OnLevelCompleted?.Invoke(levelLoader.LoadedLevelId);

            if (GameManager.Instance != null)
            {
                var manager = GameManager.Instance;
                var progress = manager.Progress;
                string key = manager.SelectedNode?.Id ?? $"main_{levelLoader.LoadedLevelId:000}";
                if (progress != null && manager.Data != null &&
                    progress.Win(key, manager.Data.Heroes.Values, out var hero))
                {
                    if (hero != null) VictoryChest.ShowHero(hero);
                    else VictoryChest.Show(progress);
                }
                else if (progress != null && progress.HasChest) VictoryChest.Show(progress);
                else Debug.LogError($"Could not save victory for {key}.", this);
            }

            Debug.Log(
                $"Level {levelLoader.LoadedLevelId} completed!",
                this
            );

            return;
        }

        BattleStagePoint nextPoint = null;

        if (stagePoints != null)
        {
            foreach (BattleStagePoint point in stagePoints)
            {
                if (point != null && point.StageId == nextStageId)
                {
                    nextPoint = point;
                    break;
                }
            }
        }

        if (nextPoint == null)
        {
            Debug.LogError($"Stage Point with ID {nextStageId} not found!", this);
            return;
        }

        IsInBattle = false;
        enemiesDefeated = false;

        // Spawn ONLY the next stage, after the previous stage was completed.
        // Keep spawning before movement as in the existing working design.
        if (!enemySpawner.SpawnStage(nextStageId))
            return;

        Debug.Log($"Moving to Stage {nextStageId}", this);
        movement.MoveTo(nextPoint.transform, OnReachedStage);
    }

    private void OnReachedStage()
    {
        if (isTransitioningStage || IsLevelComplete)
            return;

        StartCoroutine(EnterBattleRoutine());
    }

    private IEnumerator EnterBattleRoutine()
    {
        isTransitioningStage = true;

        if (battleCamera != null)
            yield return battleCamera.TransitionToBattle();

        isTransitioningStage = false;
        IsInBattle = true;
        OnBattleStarted?.Invoke(currentStage + 1);

        Debug.Log($"Reached Stage {currentStage + 1}. Battle started!", this);

        if (enemiesDefeated)
            CompleteCurrentStage();
    }

    private void OnEnemiesDefeated(int stageId)
    {
        if (stageId != currentStage + 1 || IsLevelComplete)
            return;

        enemiesDefeated = true;

        if (IsInBattle)
            CompleteCurrentStage();
    }

    [ContextMenu("Complete Current Stage")]
    public void CompleteCurrentStage()
    {
        if (!IsInBattle || IsLevelComplete || isTransitioningStage)
            return;

        StartCoroutine(ExitBattleRoutine());
    }

    private IEnumerator ExitBattleRoutine()
    {
        IsInBattle = false;
        OnBattleEnded?.Invoke(currentStage + 1);
        isTransitioningStage = true;

        // Hold the battle camera through the final pose. Count that time
        // toward the map's minimum victory delay instead of adding it twice.
        float holdStart = Time.realtimeSinceStartup;
        var boss = enemySpawner ? enemySpawner.LastDefeatedBoss : null;
        if (boss && boss.isActiveAndEnabled && boss.DefeatDuration > 0f)
        {
            yield return new WaitForSeconds(boss.DefeatDuration);
            yield return null;
        }
        float held = Time.realtimeSinceStartup - holdStart;

        if (battleCamera != null)
            yield return battleCamera.TransitionToWalking();

        if (enemySpawner != null)
            enemySpawner.ClearCurrentEnemies();

        if (currentStage + 1 == stageCount && stageCount == stagePoints.Length && finalVictoryDelay > held)
            yield return new WaitForSecondsRealtime(finalVictoryDelay - held);

        currentStage++;
        Debug.Log($"Stage {currentStage} completed!", this);

        isTransitioningStage = false;
        MoveToNextStage();
    }
}
