using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class HeroPanelAvatarsLoader : MonoBehaviour
{
    [SerializeField] private Transform contentRoot; // Assign Viewport/Content here.

    private void Start()
    {
        ApplyAvatarsToHierarchy();
    }

    [ContextMenu("Apply Avatars To Hierarchy")]
    public void ApplyAvatarsToHierarchy()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsReady || GameManager.Instance.Data == null)
        {
            Debug.LogWarning("[HeroPanelAvatarsLoader] GameManager data is not ready yet.");
            return;
        }

        if (contentRoot == null)
        {
            Debug.LogWarning("[HeroPanelAvatarsLoader] Content Root is not assigned in the Inspector.");
            return;
        }

        // Iterate over the knowledge sections.
        var zones = GameManager.Instance.Progress.IslandNames;
        var heroes = GameManager.Instance.Data.Heroes;
        int sectionIndex = 0;
        foreach (Transform section in contentRoot)
        {
            var buttons = section.GetComponentsInChildren<Button>(true);
            if (!buttons.Any(b => HeroSelectionUI.ClassFromButton(b.name) != null)) continue;
            if (sectionIndex >= zones.Count) break;
            string zone = HeroSelectionUI.ToIdPart(zones[sectionIndex++].Trim());
            foreach (Button button in buttons)
            {
                Transform buttonTransform = button.transform;
                string heroClass = HeroSelectionUI.ClassFromButton(button.name);
                if (heroClass == null) continue;

                // Find the Hero_Avatar child.
                Transform avatarTransform = buttonTransform.Find("Hero_Avatar");
                if (avatarTransform == null)
                {
                    Debug.LogWarning($"[HeroPanelAvatarsLoader] Missing Hero_Avatar in {buttonTransform.name}");
                    continue;
                }

                Image avatarImage = avatarTransform.GetComponent<Image>();
                if (avatarImage == null)
                    continue;

                if (!heroes.TryGetValue($"Hero_{zone}_{heroClass}", out HeroDefinition hero))
                    hero = heroes.Values.FirstOrDefault(h => h.Class == heroClass && h.Knowledge == "English");

                if (hero == null)
                {
                    Debug.LogWarning($"[HeroPanelAvatarsLoader] No hero found with Class='{heroClass}' in Heroes.xml");
                    continue;
                }

                Sprite sprite = HeroAvatarLoader.LoadSprite(hero.Avatar);
                avatarImage.sprite = sprite;
                avatarImage.enabled = sprite != null;
            }
        }
    }
}
