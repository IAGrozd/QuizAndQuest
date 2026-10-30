
using UnityEngine;

public class RandomEnvironmentSpawner : MonoBehaviour
{
    [Header("Possible Objects")]
    [SerializeField] private GameObject[] possiblePrefabs;

    [Header("Random Rotation")]
    [SerializeField] private bool randomizeRotation = true;
    [SerializeField] private float minYRotation = 0f;
    [SerializeField] private float maxYRotation = 360f;

    [Header("Spawn Settings")]
    [SerializeField] private Transform spawnPoint;

    private GameObject spawnedObject;

    private void Start()
    {
        SpawnRandomObject();
    }

    public void SpawnRandomObject()
    {
        if (spawnedObject != null)
        {
            Destroy(spawnedObject);
            spawnedObject = null;
        }

        if (randomizeRotation)
        {
            float randomY = Random.Range(minYRotation, maxYRotation);

            transform.localRotation = Quaternion.Euler(
                transform.localEulerAngles.x,
                randomY,
                transform.localEulerAngles.z
            );
        }

        // 0 означава да не се създава нищо.
        // 1, 2, 3... съответстват на Prefabs.
        int randomIndex = Random.Range(0, possiblePrefabs.Length + 1);

        if (randomIndex == 0)
            return;

        GameObject selectedPrefab = possiblePrefabs[randomIndex - 1];

        if (selectedPrefab == null)
            return;

        Transform target = spawnPoint != null ? spawnPoint : transform;

        spawnedObject = Instantiate(
            selectedPrefab,
            target.position,
            target.rotation,
            target
        );
    }
}
