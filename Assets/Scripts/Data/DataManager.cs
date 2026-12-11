using System;
using System.IO;
using UnityEngine;

public sealed class DataManager
{
    public const string FolderName = "GameData";
    public static string ConfigFolder => Path.Combine(Application.streamingAssetsPath, FolderName);

    public GameData LoadAll()
    {
#if UNITY_ANDROID || UNITY_WEBGL
        throw new PlatformNotSupportedException("Stage 1 synchronous XML loading targets Unity Editor and desktop builds. Android/WebGL need UnityWebRequest.");
#else
        string heroesPath = Path.Combine(ConfigFolder, "Heroes.xml");
        string enemiesPath = Path.Combine(ConfigFolder, "Enemies.xml");
        XmlValidator.Validate(heroesPath, Path.Combine(ConfigFolder, "Schemas", "Heroes.xsd"));
        XmlValidator.Validate(enemiesPath, Path.Combine(ConfigFolder, "Schemas", "Enemies.xsd"));
        HeroesDocument heroes = XmlLoader.Read<HeroesDocument>(heroesPath);
        EnemiesDocument enemies = XmlLoader.Read<EnemiesDocument>(enemiesPath);
        var result = new GameData();
        foreach (var hero in heroes.Heroes)
        {
            ValidateHero(hero);
            if (result.Heroes.ContainsKey(hero.Id)) throw new InvalidDataException("Duplicate hero ID: " + hero.Id);
            result.Heroes.Add(hero.Id, hero);
        }
        foreach (var enemy in enemies.Enemies)
        {
            ValidateEnemy(enemy);
            if (result.Enemies.ContainsKey(enemy.Id)) throw new InvalidDataException("Duplicate enemy ID: " + enemy.Id);
            result.Enemies.Add(enemy.Id, enemy);
        }
        return result;
#endif
    }

    public static void ValidateHero(HeroDefinition h)
    {
        if (h == null || string.IsNullOrWhiteSpace(h.Id) || string.IsNullOrWhiteSpace(h.Class) || string.IsNullOrWhiteSpace(h.Knowledge))
            throw new InvalidDataException("Hero needs Id, Class and Knowledge.");
        if (h.Stats == null || h.Stats.MaxHp <= 0 || h.Stats.AttackDamage < 0)
            throw new InvalidDataException("Invalid stats for hero " + h.Id);
    }

    public static void ValidateEnemy(EnemyDefinition e)
    {
        if (e == null || string.IsNullOrWhiteSpace(e.Id) || string.IsNullOrWhiteSpace(e.KnowledgeId))
            throw new InvalidDataException("Enemy needs ID and KnowledgeId.");
        if (e.MaxHP <= 0 || e.Damage < 0 || e.DodgeChance < 0f || e.DodgeChance > 1f || e.CounterChance < 0f || e.CounterChance > 1f)
            throw new InvalidDataException("Invalid stats for enemy " + e.Id);
    }
}