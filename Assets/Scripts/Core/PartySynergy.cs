using System;

public static class PartySynergy
{
    public const int DamageBonus = 20;

    public static bool EligibleClass(string name) =>
        !string.IsNullOrWhiteSpace(name);

    public static string SharedValue(GameManager manager, bool byClass)
    {
        string shared = null;
        if (manager == null || manager.Data == null) return null;
        for (int i = 0; i < 3; i++)
        {
            var slot = manager.GetSelectedHero(i);
            if (slot?.Prefab == null || string.IsNullOrEmpty(slot.HeroId) ||
                !manager.Data.Heroes.TryGetValue(slot.HeroId, out var hero)) return null;
            string value = (byClass ? hero.Class : hero.Knowledge)?.Trim();
            if (string.IsNullOrEmpty(value) || (byClass && !EligibleClass(value))) return null;
            if (shared != null && !string.Equals(shared, value, StringComparison.OrdinalIgnoreCase)) return null;
            shared = value;
        }
        return shared;
    }
}
