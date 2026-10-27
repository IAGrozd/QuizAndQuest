using System.Collections.Generic;

public class GameData
{
    public readonly Dictionary<string, HeroDefinition> Heroes = new Dictionary<string, HeroDefinition>();
    public readonly Dictionary<string, EnemyDefinition> Enemies = new Dictionary<string, EnemyDefinition>();

    public HeroDefinition GetHero(string id)
    {
        if (!Heroes.TryGetValue(id, out HeroDefinition result))
            throw new KeyNotFoundException("Unknown hero ID: " + id);
        return result;
    }

    public EnemyDefinition GetEnemy(string id)
    {
        if (!Enemies.TryGetValue(id, out EnemyDefinition result))
            throw new KeyNotFoundException("Unknown enemy ID: " + id);
        return result;
    }
}
