using System.IO;
using UnityEngine;

public static class HeroAvatarLoader
{
    // Profile saves use the original sprite names, independent of the English skin.
    public static string ProfileId(string avatarPath)
    {
        const string suffix = "_English";
        string file = Path.GetFileNameWithoutExtension(avatarPath);
        return file != null && file.EndsWith(suffix, System.StringComparison.Ordinal)
            ? file.Substring(0, file.Length - suffix.Length) : file;
    }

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

        if (normalized.StartsWith("Heroes/Avatars/"))
        {
            var round = Resources.Load<Sprite>("Heroes/Round/" + Path.GetFileName(normalized));
            if (round) return round;
        }
        return Resources.Load<Sprite>(normalized);
    }
}
