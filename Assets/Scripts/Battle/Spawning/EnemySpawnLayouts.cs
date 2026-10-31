
using UnityEngine;

public class EnemySpawnLayouts : MonoBehaviour
{
    [Header("Layouts by Enemy Count")]
    [SerializeField] private EnemySpawnLayout layout1;
    [SerializeField] private EnemySpawnLayout layout2;
    [SerializeField] private EnemySpawnLayout layout3;
    [SerializeField] private EnemySpawnLayout layout4;

    public EnemySpawnLayout GetLayout(int enemyCount)
    {
        switch (enemyCount)
        {
            case 1: return layout1;
            case 2: return layout2;
            case 3: return layout3;
            case 4: return layout4;
            default:
                Debug.LogWarning(
                    $"Unsupported enemy count: {enemyCount}",
                    this
                );
                return null;
        }
    }

    public void ActivateLayout(int enemyCount)
    {
        SetLayoutActive(layout1, enemyCount == 1);
        SetLayoutActive(layout2, enemyCount == 2);
        SetLayoutActive(layout3, enemyCount == 3);
        SetLayoutActive(layout4, enemyCount == 4);
    }

    private void SetLayoutActive(
        EnemySpawnLayout layout,
        bool active
    )
    {
        if (layout != null)
            layout.gameObject.SetActive(active);
    }
}
