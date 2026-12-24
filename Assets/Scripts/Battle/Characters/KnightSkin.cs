using System;
using UnityEngine;

public static class KnightSkin
{
    public static void Apply(GameObject instance, string heroId)
    {
        // HeroSkin handles the short English ID and its sword separately.
        const string prefix = "Hero_";
        const string suffix = "_Hero";
        if (!instance || string.IsNullOrEmpty(heroId) || heroId.Length <= prefix.Length + suffix.Length ||
            !heroId.StartsWith(prefix, StringComparison.Ordinal) || !heroId.EndsWith(suffix, StringComparison.Ordinal))
            return;

        string zone = heroId.Substring(prefix.Length, heroId.Length - prefix.Length - suffix.Length);
        var skin = Resources.Load<Material>($"KnightSkins/{zone}/Knight");
        if (!skin)
        {
            Debug.LogWarning($"Missing Knight material for {heroId}", instance);
            return;
        }

        foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (renderer.sharedMaterial && renderer.sharedMaterial.name == "Hero_Knight")
                renderer.sharedMaterial = skin;
    }
}
