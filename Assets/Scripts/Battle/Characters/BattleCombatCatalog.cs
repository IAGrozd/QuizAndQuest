using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;

public class BattleCombatCatalog : MonoBehaviour
{
    [Header("Assign XML TextAssets from Resources")]
    [SerializeField] private TextAsset heroesXml;
    [SerializeField] private TextAsset englishEnemiesXml;

    [Serializable]
    public class HeroAlias
    {
        [Tooltip("HeroId already used by GameManager HeroSelection")]
        public string SelectionHeroId;
        [Tooltip("Actual Hero Id in Heroes.xml")]
        public string XmlHeroId;
    }
    [SerializeField] private HeroAlias[] heroIdAliases;
    private readonly Dictionary<string, XElement> heroes = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, XElement> enemies = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);

    private void Awake()
    {
        Load(heroesXml, "Hero", heroes);
        LoadEnemies(GameManager.Instance?.SelectedNode);
        if (heroes.Count != 70)
            Debug.LogError($"BattleCombatCatalog: Loaded {heroes.Count} heroes; expected 70. " +
                "Check BattleCombatCatalog > Heroes Xml (must be the updated Resources/Heroes/XML/Heroes.xml).", this);
        else
            Debug.Log("BattleCombatCatalog: Loaded 70 hero definitions.", this);
    }

    public void LoadEnemies(LevelProgressSystem.LevelInfo node)
    {
        enemies.Clear();
        var source = node == null ? englishEnemiesXml :
            Resources.Load<TextAsset>(node.EnemiesFile);
        if (!source)
        {
            Debug.LogError($"Missing enemy definitions for {node?.AreaId}.", this);
            return;
        }
        Load(source, "Enemy", enemies);
    }

    private void Load(TextAsset asset, string tag, Dictionary<string, XElement> result)
    {
        if (asset == null) { Debug.LogWarning($"BattleCombatCatalog: {tag} XML is not assigned", this); return; }
        try
        {
            foreach (XElement item in XDocument.Parse(asset.text).Root.Elements(tag))
            {
                string id = (string)item.Attribute("Id");
                if (!string.IsNullOrEmpty(id)) result[id] = item;
            }
        }
        catch (Exception ex) { Debug.LogError($"BattleCombatCatalog: {asset.name}: {ex.Message}", this); }
    }

    public bool Configure(BattleUnit unit, string id, string prefabName)
    {
        if (unit == null) return false;
        bool hero = unit.Team == BattleUnit.Side.Hero;
        var dict = hero ? heroes : enemies;
        string key = id;
        if (hero)
        {
            foreach (HeroAlias alias in heroIdAliases ?? Array.Empty<HeroAlias>())
                if (alias != null && alias.SelectionHeroId == id) { key = alias.XmlHeroId; break; }
        }
        // Each knowledge-area hero shares a prefab with other areas. Searching heroes
        // by prefab is unsafe: a Logic Mage could silently load the English Mage XML.
        // Compatibility with old saved IDs, including the renamed Logic area.
        if (hero && string.Equals(key, "Hero_Knight", StringComparison.OrdinalIgnoreCase))
            key = "Hero_Hero";
        if (hero && !string.IsNullOrEmpty(key))
            key = key.Replace("Hero_LogicCriticalThinking_", "Hero_Logic_")
                     .Replace("Hero_ArtAndCulture_", "Hero_ArtCulture_");

        XElement definition;
        if (!dict.TryGetValue(key ?? "", out definition) && !hero)
            definition = dict.Values.FirstOrDefault(e =>
                string.Equals((string)e.Element("PrefabId"), prefabName, StringComparison.OrdinalIgnoreCase)
                || string.Equals((string)e.Attribute("Id"), prefabName, StringComparison.OrdinalIgnoreCase));
        if (!hero && definition == null && unit.TryGetComponent<BossCombat>(out var boss))
        {
            var fallback = unit.GetComponent<BattleCombatStats>() ?? unit.gameObject.AddComponent<BattleCombatStats>();
            boss.ConfigureFallback(fallback);
            return true;
        }
        if (definition == null)
        {
            Debug.LogError($"No XML {(hero ? "Hero" : "Enemy")} matching '{id}' / '{prefabName}'. Configure Hero ID aliases if needed.", unit);
            return false;
        }
        XElement statsElement = definition.Element("Stats");
        if (statsElement == null) return false;
        BattleCombatStats stats = unit.GetComponent<BattleCombatStats>();
        if (stats == null) stats = unit.gameObject.AddComponent<BattleCombatStats>();
        XElement defense = definition.Element("Defense");
        string definitionId = (string)definition.Attribute("Id");
        string className = ((string)definition.Element("Class"))?.Trim();
        // Role describes AI behaviour. Enemy IDs use Class_Variant.
        if (!hero && string.IsNullOrWhiteSpace(className))
            className = definitionId.Split('_')[0].Trim();
        stats.Configure(definitionId, (string)definition.Element("Knowledge"),
            className, (int?)statsElement.Attribute("MaxHp") ?? 1,
            (int?)statsElement.Attribute("AttackDamage") ?? 0,
            (int?)statsElement.Attribute("DodgeChancePercent") ?? 0,
            (int?)statsElement.Attribute("CounterChancePercent") ?? 0,
            (int?)statsElement.Attribute("CounterDamagePercent") ?? (int?)defense?.Attribute("CounterDamagePercent") ?? 0,
            (string)defense?.Attribute("Reaction") ?? "");
        if (hero)
        {
            stats.SetHeroDefense((int?)defense?.Attribute("DamageTakenPercent") ?? 100,
                (int?)defense?.Attribute("ManaRegenOnCounter") ?? 0);
            Debug.Log($"Hero XML mapped: selected '{id}' -> '{stats.DefinitionId}', " +
                $"Class='{stats.ClassName}', Knowledge='{stats.Knowledge}'.", unit);
        }
        else
        {
            XElement ai = definition.Element("TargetingAI");
            XElement rage = definition.Element("EnragedPhase");
            stats.SetEnemyBehavior(
                (int?)ai?.Attribute("LowHpThresholdPercent") ?? 30,
                (int?)ai?.Attribute("LowHpTargetChancePercent") ?? 70,
                (string)ai?.Attribute("PreferredTargetClasses") ?? "",
                (int?)ai?.Attribute("PreferredClassChancePercent") ?? 0,
                (bool?)rage?.Attribute("Enabled") ?? false,
                (int?)rage?.Attribute("HpThresholdPercent") ?? 25,
                (int?)rage?.Attribute("DamageBonusPercent") ?? 20,
                (int?)rage?.Attribute("DefenseReductionPercent") ?? 0);
        }
        return true;
    }
}
