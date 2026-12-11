#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class XmlDataSync
{
    private static string HeroFile => Path.Combine(DataManager.ConfigFolder, "Heroes.xml");
    private static string EnemyFile => Path.Combine(DataManager.ConfigFolder, "Enemies.xml");
    private static string HeroSchema => Path.Combine(DataManager.ConfigFolder, "Schemas", "Heroes.xsd");
    private static string EnemySchema => Path.Combine(DataManager.ConfigFolder, "Schemas", "Enemies.xsd");

    public static void LoadHero(HeroAuthoring component)
    {
        XmlValidator.Validate(HeroFile, HeroSchema);
        var document = XmlLoader.Read<HeroesDocument>(HeroFile);
        var hero = document.Heroes.FirstOrDefault(x => x.Id == component.heroId);
        if (hero == null) throw new InvalidDataException("Hero ID not found: " + component.heroId);
        Undo.RecordObject(component, "Load Hero from XML");
        component.displayName = hero.Name;
        component.classId = hero.Class;
        component.knowledgeId = hero.Knowledge;
        component.avatarPath = hero.Avatar;
        if (hero.Stats != null)
        {
            component.maxHP = hero.Stats.MaxHp;
            component.damage = hero.Stats.AttackDamage;
        }
        EditorUtility.SetDirty(component);
    }

    public static void SaveHero(HeroAuthoring component)
    {
        var document = XmlLoader.Read<HeroesDocument>(HeroFile);
        var hero = document.Heroes.FirstOrDefault(x => x.Id == component.heroId);
        if (hero == null) throw new InvalidDataException("Hero ID not found: " + component.heroId);
        hero.Name = component.displayName;
        hero.Class = component.classId;
        hero.Knowledge = component.knowledgeId;
        hero.Avatar = component.avatarPath;
        if (hero.Stats == null) hero.Stats = new HeroStatsData();
        hero.Stats.MaxHp = component.maxHP;
        hero.Stats.AttackDamage = component.damage;
        DataManager.ValidateHero(hero);
        XmlLoader.Write(HeroFile, document);
        try { XmlValidator.Validate(HeroFile, HeroSchema); }
        catch { RestoreBackup(HeroFile); throw; }
        AssetDatabase.Refresh();
    }

    public static void LoadEnemy(EnemyAuthoring component)
    {
        XmlValidator.Validate(EnemyFile, EnemySchema);
        var document = XmlLoader.Read<EnemiesDocument>(EnemyFile);
        var enemy = document.Enemies.FirstOrDefault(x => x.Id == component.enemyId);
        if (enemy == null) throw new InvalidDataException("Enemy ID not found: " + component.enemyId);
        Undo.RecordObject(component, "Load Enemy from XML");
        component.displayName = enemy.Name;
        component.knowledgeId = enemy.KnowledgeId;
        component.behaviorId = enemy.BehaviorId;
        component.maxHP = enemy.MaxHP;
        component.damage = enemy.Damage;
        component.dodgeChance = enemy.DodgeChance;
        component.counterChance = enemy.CounterChance;
        EditorUtility.SetDirty(component);
    }

    public static void SaveEnemy(EnemyAuthoring component)
    {
        var document = XmlLoader.Read<EnemiesDocument>(EnemyFile);
        var enemy = document.Enemies.FirstOrDefault(x => x.Id == component.enemyId);
        if (enemy == null) throw new InvalidDataException("Enemy ID not found: " + component.enemyId);
        enemy.Name = component.displayName;
        enemy.KnowledgeId = component.knowledgeId;
        enemy.BehaviorId = component.behaviorId;
        enemy.MaxHP = component.maxHP;
        enemy.Damage = component.damage;
        enemy.DodgeChance = component.dodgeChance;
        enemy.CounterChance = component.counterChance;
        DataManager.ValidateEnemy(enemy);
        XmlLoader.Write(EnemyFile, document);
        try { XmlValidator.Validate(EnemyFile, EnemySchema); }
        catch { RestoreBackup(EnemyFile); throw; }
        AssetDatabase.Refresh();
    }

    private static void RestoreBackup(string path)
    {
        if (File.Exists(path + ".bak")) File.Copy(path + ".bak", path, true);
        AssetDatabase.Refresh();
    }
}
#endif