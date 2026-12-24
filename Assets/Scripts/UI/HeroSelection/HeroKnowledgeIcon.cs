using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public sealed class HeroKnowledgeIcon : MonoBehaviour
{
    public void Show(HeroDefinition hero)
    {
        var image = GetComponent<Image>();
        string area = hero?.Knowledge?.Trim();
        if (area == "Art & Culture") area = "ArtCulture";
        image.sprite = string.IsNullOrEmpty(area) ? null :
            Resources.Load<Sprite>("Heroes/KnowledgeIcons/" + area);
        image.enabled = image.sprite != null;
    }
}
