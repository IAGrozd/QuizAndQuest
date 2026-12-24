using UnityEngine;

public static class HeroSkin
{
    public static void Apply(GameObject instance, string heroId)
    {
        if (!instance || string.IsNullOrEmpty(heroId)) return;

        // English IDs omit the zone. Hero is the catalog name for Knight.
        var parts = heroId.Split('_');
        if (parts.Length < 2 || parts.Length > 3 || parts[0] != "Hero" || parts[1].Length == 0) return;
        string zone = parts.Length == 2 ? "English" : parts[1];
        string heroClass = parts[parts.Length - 1];

        switch (heroClass)
        {
            case "Hero":
                if (zone == "English")
                    ApplyEquipment(instance, zone, "Knight");
                else
                    KnightSkin.Apply(instance, heroId);
                break;
            case "Tank":
            case "Assassin":
            case "Mage":
            case "Healer":
            case "Undead":
            case "Druid":
                ApplyEquipment(instance, zone, heroClass);
                break;
        }
    }

    private static void ApplyEquipment(GameObject instance, string zone, string heroClass)
    {
        // The Undead prefab retains the original model's material name.
        string bodyMaterial = heroClass == "Undead" ? "Hero_Zombe" : "Hero_" + heroClass;
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            string part;
            if (renderer is SkinnedMeshRenderer && renderer.sharedMaterial &&
                renderer.sharedMaterial.name == bodyMaterial)
                part = heroClass;
            else if (heroClass == "Knight" && renderer.name == "Hero_Sword")
                part = "Sword";
            else if (heroClass == "Assassin" && renderer.name == "Assassin_Dagger" && renderer.transform.parent)
            {
                string hand = renderer.transform.parent.name;
                if (hand.EndsWith(":LeftHand")) part = "LeftDagger";
                else if (hand.EndsWith(":RightHand")) part = "RightDagger";
                else continue;
            }
            else if ((heroClass == "Mage" || heroClass == "Druid") && renderer.name == heroClass + "_Staff")
                part = "Staff";
            else if (heroClass == "Healer" && renderer.name == "Healer_Mace")
                part = "Mace";
            else if (heroClass == "Undead" && renderer.name == "Undead_Scythe")
                part = "Scythe";
            else if (heroClass == "Tank" && renderer.name == "Tank_Shield")
                part = "Shield";
            else if (heroClass == "Tank" && renderer.name == "Tank_Hammer")
                part = "Hammer";
            else
                continue;

            var material = Resources.Load<Material>($"{heroClass}Skins/{zone}/{part}");
            if (material)
                renderer.sharedMaterial = material;
            else
                Debug.LogWarning($"Missing {heroClass} material for {zone}/{part}", instance);
        }
    }
}
