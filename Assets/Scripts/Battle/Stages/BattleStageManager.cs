
using System.Collections;
using UnityEngine;

public class BattleStageManager : MonoBehaviour
{
    [Header("Stage Configuration")]
    [SerializeField] private BattleStagePoint[] stagePoints;

    [Header("Enemy Spawning")]
    [SerializeField] private StageEnemySpawner enemySpawner;

    [Header("Camera")]
    [SerializeField] private BattleCameraController battleCamera;

    [Header("Current Progress")]
    [SerializeField] private int currentStage = 0;

    private BattleStageMovement movement;
    private bool isTransitioningStage;
    private bool enemiesDefeated;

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

        MoveToNextStage();
    }

    private void OnDestroy()
    {
        if (enemySpawner != null)
            enemySpawner.OnStageEnemiesDefeated -= OnEnemiesDefeated;
    }

    private void MoveToNextStage()
    {
        if (movement == null || IsLevelComplete)
            return;

        int nextStageId = currentStage + 1;

        if (stagePoints == null ||
            nextStageId > stagePoints.Length)
        {
            IsLevelComplete = true;
            Debug.Log("All stages completed!");
            return;
        }

        BattleStagePoint nextPoint = null;

        foreach (BattleStagePoint point in stagePoints)
        {
            if (point != null && point.StageId == nextStageId)
            {
                nextPoint = point;
                break;
            }
        }

        if (nextPoint == null)
        {
            Debug.LogError(
                $"Stage Point with ID {nextStageId} not found!",
                this
            );
            return;
        }

        IsInBattle = false;
        enemiesDefeated = false;

        // Enemies appear before the heroes begin moving.
        if (enemySpawner != null)
        {
            if (!enemySpawner.SpawnStage(nextStageId))
                return;
        }

        Debug.Log($"Moving to Stage {nextStageId}");

        movement.MoveTo(
            nextPoint.transform,
            OnReachedStage
        );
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

        Debug.Log(
            $"Reached Stage {currentStage + 1}. Battle started!"
        );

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
        if (!IsInBattle ||
            IsLevelComplete ||
            isTransitioningStage)
        {
            return;
        }

        StartCoroutine(ExitBattleRoutine());
    }

    private IEnumerator ExitBattleRoutine()
    {
        IsInBattle = false;
        isTransitioningStage = true;

        if (battleCamera != null)
            yield return battleCamera.TransitionToWalking();

        if (enemySpawner != null)
            enemySpawner.ClearCurrentEnemies();

        currentStage++;

        Debug.Log($"Stage {currentStage} completed!");

        isTransitioningStage = false;
        MoveToNextStage();
    }
}
