
using UnityEngine;

public class BattleStagePoint : MonoBehaviour
{
    [Min(1)]
    [SerializeField] private int stageId = 1;

    public int StageId => stageId;

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, 1f);
    }
}
