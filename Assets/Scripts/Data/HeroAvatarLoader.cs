using System.IO;
using UnityEngine;

public static class HeroAvatarLoader
{
    public static Sprite LoadSprite(string avatarPath)
    {
        if (string.IsNullOrWhiteSpace(avatarPath))
            return null;

        string normalized = avatarPath.Replace("\\", "/").Trim();

        const string resourcesPrefix = "Assets/Resources/";
        if (normalized.StartsWith(resourcesPrefix))
            normalized = normalized.Substring(resourcesPrefix.Length);

        string extension = Path.GetExtension(normalized);
        if (!string.IsNullOrEmpty(extension))
            normalized = normalized.Substring(0, normalized.Length - extension.Length);

        return Resources.Load<Sprite>(normalized);
    }
}