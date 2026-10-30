
using UnityEngine;

public class BattleStageManager : MonoBehaviour
{
    [Header("Stage Configuration")]
    [SerializeField] private BattleStagePoint[] stagePoints;

    [Header("Current Progress")]
    [SerializeField] private int currentStage = 0;

    private BattleStageMovement movement;

    public int CurrentStage => currentStage;
    public bool IsInBattle { get; private set; }
    public bool IsLevelComplete { get; private set; }

    private void Awake()
    {
        movement = GetComponent<BattleStageMovement>();
    }

    private void Start()
    {
        currentStage = 0;
        IsInBattle = false;
        IsLevelComplete = false;

        MoveToNextStage();
    }

    private void MoveToNextStage()
    {
        if (movement == null || IsLevelComplete)
            return;

        int nextStageId = currentStage + 1;

        if (nextStageId > stagePoints.Length)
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

        Debug.Log($"Moving to Stage {nextStageId}");

        movement.MoveTo(nextPoint.transform, OnReachedStage);
    }

    private void OnReachedStage()
    {
        IsInBattle = true;

        Debug.Log(
            $"Reached Stage {currentStage + 1}. Battle started!"
        );
    }

    [ContextMenu("Complete Current Stage")]
    public void CompleteCurrentStage()
    {
        if (!IsInBattle || IsLevelComplete)
            return;

        IsInBattle = false;
        currentStage++;

        Debug.Log($"Stage {currentStage} completed!");

        MoveToNextStage();
    }
}
