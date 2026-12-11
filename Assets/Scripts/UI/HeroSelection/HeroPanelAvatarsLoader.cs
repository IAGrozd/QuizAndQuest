using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class HeroPanelAvatarsLoader : MonoBehaviour
{
    [SerializeField] private Transform contentRoot; // Завлечи тук Viewport/Content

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
            Debug.LogWarning("[HeroPanelAvatarsLoader] Content Root не е зададен в Inspector.");
            return;
        }

        // Обхожда всички секции (English Knowledge (1), (2) и т.н.)
        foreach (Transform section in contentRoot)
        {
            // Обхожда всички бутони в секцията (HeroButton_Hero, HeroButton_Tank и т.н.)
            foreach (Transform buttonTransform in section)
            {
                if (!buttonTransform.name.StartsWith("HeroButton_"))
                    continue;

                // Взима името на класа след "HeroButton_" (напр. "Hero", "Tank", "Mage"...)
                string heroClass = buttonTransform.name.Substring("HeroButton_".Length);

                // Намира дъщерния обект "Hero_Avatar"
                Transform avatarTransform = buttonTransform.Find("Hero_Avatar");
                if (avatarTransform == null)
                {
                    Debug.LogWarning($"[HeroPanelAvatarsLoader] Липсва Hero_Avatar в {buttonTransform.name}");
                    continue;
                }

                Image avatarImage = avatarTransform.GetComponent<Image>();
                if (avatarImage == null)
                    continue;

                // Намира съответния герой от XML по Class (а при повече предмети по-късно може да филтрираме и по Knowledge)
                HeroDefinition hero = GameManager.Instance.Data.Heroes.Values
                    .FirstOrDefault(h => h.Class == heroClass);

                if (hero == null)
                {
                    Debug.LogWarning($"[HeroPanelAvatarsLoader] Не е намерен герой с Class='{heroClass}' в Heroes.xml");
                    continue;
                }

                Sprite sprite = HeroAvatarLoader.LoadSprite(hero.Avatar);
                avatarImage.sprite = sprite;
                avatarImage.enabled = sprite != null;
            }
        }
    }
}