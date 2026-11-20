using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using UnityEngine;

// Attach to an active GameObject in Map_1. Runs in Awake, before StageManager.Start.
public class EnglishZoneLevelLoader : MonoBehaviour
{
    [Serializable]
    private class EnemyPrefabEntry
    {
        public string enemyId;
        public GameObject prefab;
    }

    [Serializable]
    private class StageLayoutEntry
    {
        [Range(1, 5)] public int stageId = 1;
        public EnemySpawnLayouts layouts;
    }

    [Header("XML files (TextAssets)")]
    [SerializeField] private TextAsset zoneXml;
    [SerializeField] private TextAsset zoneXsd;

    [Header("Existing stage spawning system")]
    [SerializeField] private StageEnemySpawner stageEnemySpawner;
    [SerializeField] private StageLayoutEntry[] stageLayouts = new StageLayoutEntry[5];

    [Header("Enemy IDs -> Prefabs")]
    [SerializeField] private EnemyPrefabEntry[] enemyPrefabs;

    public int LoadedLevelId { get; private set; }
    public int LoadedStageCount { get; private set; }
    public bool IsLoaded { get; private set; }

    private void Awake()
    {
        LoadSelectedLevel();
    }

    public void LoadSelectedLevel()
    {
        IsLoaded = false;
        LoadedStageCount = 0;

        try
        {
            if (GameManager.Instance == null)
                throw new InvalidOperationException("GameManager is missing.");
            if (zoneXml == null || zoneXsd == null || stageEnemySpawner == null)
                throw new InvalidOperationException("Assign Zone XML, XSD and StageEnemySpawner in Inspector.");

            var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema };
            using (var xsdReader = XmlReader.Create(new StringReader(zoneXsd.text)))
                settings.Schemas.Add(null, xsdReader);
            settings.ValidationEventHandler += (sender, args) =>
                throw new XmlSchemaValidationException(args.Message, args.Exception);

            XDocument doc;
            using (var reader = XmlReader.Create(new StringReader(zoneXml.text), settings))
                doc = XDocument.Load(reader);

            XElement zone = doc.Root;
            if (zone == null || (string)zone.Attribute("Id") != "EnglishZone" ||
                (int?)zone.Attribute("MapId") != 1)
                throw new InvalidOperationException("Expected EnglishZone with MapId=1.");

            int levelId = GameManager.Instance.SelectedLevel;
            var level = zone.Elements("Level")
                .SingleOrDefault(x => (int)x.Attribute("Id") == levelId);
            if (level == null)
                throw new InvalidOperationException($"Level {levelId} was not found in XML.");

            var stages = level.Elements("Stage").ToArray();
            if (stages.Length < 1 || stages.Length > 5)
                throw new InvalidOperationException("A level must have 1–5 stages.");

            var prefabsById = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            if (enemyPrefabs != null)
            {
                foreach (var entry in enemyPrefabs)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.enemyId) || entry.prefab == null)
                        continue;
                    if (prefabsById.ContainsKey(entry.enemyId))
                        throw new InvalidOperationException($"Duplicate enemy ID: {entry.enemyId}");
                    prefabsById.Add(entry.enemyId, entry.prefab);
                }
            }

            var layoutsById = new Dictionary<int, EnemySpawnLayouts>();
            if (stageLayouts != null)
            {
                foreach (var entry in stageLayouts)
                {
                    if (entry == null || entry.layouts == null)
                        continue;
                    if (layoutsById.ContainsKey(entry.stageId))
                        throw new InvalidOperationException($"Duplicate stage layout ID: {entry.stageId}");
                    layoutsById.Add(entry.stageId, entry.layouts);
                }
            }

            var configurations = new List<StageEnemySetup>();
            for (int i = 0; i < stages.Length; i++)
            {
                XElement stage = stages[i];
                int stageId = (int)stage.Attribute("Id");
                if (stageId != i + 1)
                    throw new InvalidOperationException("Stage IDs must be consecutive starting at 1.");
                if (!layoutsById.TryGetValue(stageId, out var layouts))
                    throw new InvalidOperationException($"Missing layout reference for Stage {stageId}.");

                string[] enemyIds = stage.Elements("Enemy")
                    .Select(x => (string)x.Attribute("Id")).ToArray();
                if (enemyIds.Length < 1 || enemyIds.Length > 4)
                    throw new InvalidOperationException($"Stage {stageId} needs 1–4 enemies.");

                var prefabs = new GameObject[enemyIds.Length];
                for (int j = 0; j < enemyIds.Length; j++)
                {
                    if (!prefabsById.TryGetValue(enemyIds[j], out var prefab))
                        throw new InvalidOperationException($"No prefab registered for enemy ID '{enemyIds[j]}'.");
                    prefabs[j] = prefab;
                }

                configurations.Add(new StageEnemySetup
                {
                    StageId = stageId,
                    SpawnLayouts = layouts,
                    EnemyPrefabs = prefabs
                });
            }

            // Configures data only; DOES NOT spawn any enemies.
            stageEnemySpawner.SetStageConfiguration(configurations.ToArray());
            LoadedLevelId = levelId;
            LoadedStageCount = stages.Length;
            IsLoaded = true;
            Debug.Log($"EnglishZone loaded: Level {levelId}, {stages.Length} stages.", this);
        }
        catch (Exception e)
        {
            Debug.LogError($"EnglishZoneLevelLoader failed: {e}", this);
            enabled = false;
        }
    }
}
