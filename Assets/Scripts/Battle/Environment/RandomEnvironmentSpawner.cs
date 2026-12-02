
using System;
using UnityEngine;
using Random = UnityEngine.Random;

public class RandomEnvironmentSpawner : MonoBehaviour
{
    [Serializable]
    public class SpawnableObject
    {
        public GameObject prefab;

        [Header("Random Scale")]
        public float minScale = 1f;
        public float maxScale = 1f;
    }

    [Header("Possible Objects")]
    [SerializeField] private SpawnableObject[] possiblePrefabs;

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

        // 0 means no object will spawn.
        int randomIndex = Random.Range(0, possiblePrefabs.Length + 1);

        if (randomIndex == 0)
            return;

        SpawnableObject selectedObject = possiblePrefabs[randomIndex - 1];

        if (selectedObject == null || selectedObject.prefab == null)
            return;

        Transform target = spawnPoint != null ? spawnPoint : transform;

        spawnedObject = Instantiate(
            selectedObject.prefab,
            target.position,
            target.rotation,
            target
        );

        // Random uniform scale for the selected prefab.
        float randomScale = Random.Range(
            Mathf.Min(selectedObject.minScale, selectedObject.maxScale),
            Mathf.Max(selectedObject.minScale, selectedObject.maxScale)
        );

        // Multiply the prefab's original scale.
        spawnedObject.transform.localScale *= randomScale;
    }
}
