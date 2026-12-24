using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class HeroSelectionUI : MonoBehaviour
{
    [Serializable]
    public class HeroButtonEntry
    {
        public string HeroId;
        public GameObject HeroPrefab;
        public Button Button;
    }

    [Header("Available Heroes - keep the existing 7 English entries as prefab references")]
    [SerializeField] private HeroButtonEntry[] heroes;

    [Header("All Knowledge Areas - automatically find 7 buttons in each section")]
    [SerializeField] private bool autoRegisterAllKnowledgeAreas = true;
    [Tooltip("Assign HeroesScrollView / Viewport / Content, or leave empty for auto-search under this object.")]
    [SerializeField] private Transform contentRoot;
    private string[] knowledgeAreas;

    [Header("Button Colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = new Color(0.5f, 1f, 0.5f, 1f);

    private GameManager gameManager;
    private readonly List<HeroButtonEntry> activeHeroes = new List<HeroButtonEntry>();

    private void Start()
    {
        gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            Debug.LogError("HeroSelectionUI: GameManager missing!", this);
            return;
        }

        knowledgeAreas = new List<string>(gameManager.Progress.IslandNames).ToArray();
        BuildButtonEntries();
        // Bind the existing HeroSelectionPanel/ItemsToolTip without touching hero selection.
        HeroSelectionTooltip hoverTooltip = GetComponent<HeroSelectionTooltip>();
        if (hoverTooltip == null) hoverTooltip = gameObject.AddComponent<HeroSelectionTooltip>();
        hoverTooltip.Configure(activeHeroes, contentRoot);
        for (int i = 0; i < activeHeroes.Count; i++)
        {
            HeroButtonEntry entry = activeHeroes[i];
            // Capture the entry, not the loop index: exactly one listener per discovered button.
            if (entry != null && entry.Button != null)
            {
                var icon = entry.Button.GetComponentInChildren<HeroKnowledgeIcon>(true);
                if (icon != null && gameManager.Data != null &&
                    gameManager.Data.Heroes.TryGetValue(entry.HeroId, out var definition))
                    icon.Show(definition);
                entry.Button.onClick.AddListener(() => ToggleHero(entry));
            }
        }

        gameObject.AddComponent<HeroShop>().Bind(gameManager, activeHeroes);
        gameManager.OnHeroSelectionChanged += RefreshUI;
        RefreshUI();
    }

    private void OnDestroy()
    {
        if (gameManager != null)
            gameManager.OnHeroSelectionChanged -= RefreshUI;
        // Intentionally do not remove other components' listeners.
    }

    private void BuildButtonEntries()
    {
        activeHeroes.Clear();
        if (heroes == null) return;

        // The original seven inspector references are the authoritative class->prefab mapping.
        var prefabsByClass = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        var originalIdsByClass = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (HeroButtonEntry entry in heroes)
        {
            if (entry == null || entry.Button == null || entry.HeroPrefab == null) continue;
            string heroClass = ClassFromButton(entry.Button.name);
            if (string.IsNullOrEmpty(heroClass)) continue;
            prefabsByClass[heroClass] = entry.HeroPrefab;
            originalIdsByClass[heroClass] = entry.HeroId;
        }

        if (!autoRegisterAllKnowledgeAreas)
        {
            foreach (HeroButtonEntry entry in heroes)
                if (entry != null) activeHeroes.Add(entry);
            return;
        }

        if (contentRoot == null)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == "Content" && t.parent != null && t.parent.name == "Viewport")
                {
                    contentRoot = t;
                    break;
                }
        }
        if (contentRoot == null)
        {
            Debug.LogWarning("HeroSelectionUI: Content root not found, using original 7 Inspector buttons.", this);
            foreach (HeroButtonEntry entry in heroes)
                if (entry != null) activeHeroes.Add(entry);
            return;
        }

        int sectionIndex = 0;
        foreach (Transform section in contentRoot)
        {
            // Ignore non-zone children and preserve the original section order.
            var foundButtons = section.GetComponentsInChildren<Button>(true);
            int validCount = 0;
            foreach (Button button in foundButtons)
                if (!string.IsNullOrEmpty(ClassFromButton(button.name))) validCount++;
            if (validCount == 0) continue;

            if (knowledgeAreas == null || sectionIndex >= knowledgeAreas.Length)
            {
                Debug.LogError("HeroSelectionUI: More knowledge sections than configured Knowledge Areas!", this);
                break;
            }
            string knowledge = knowledgeAreas[sectionIndex].Trim();
            string idZone = ToIdPart(knowledge);
            UpdateSectionTitle(section, knowledge);
            Debug.Log($"HeroSelectionUI: section '{section.name}' -> '{knowledge}', ID prefix 'Hero_{idZone}_'.", section);
            sectionIndex++;

            foreach (Button button in foundButtons)
            {
                string heroClass = ClassFromButton(button.name);
                if (string.IsNullOrEmpty(heroClass)) continue;
                if (!prefabsByClass.TryGetValue(heroClass, out GameObject prefab))
                {
                    Debug.LogWarning($"HeroSelectionUI: No prefab mapping for class {heroClass}.", button);
                    continue;
                }
                string heroId = knowledge.Equals("English", StringComparison.OrdinalIgnoreCase)
                    ? (heroClass == "Hero" ? "Hero_Hero" : originalIdsByClass[heroClass])
                    : $"Hero_{idZone}_{heroClass}";
                activeHeroes.Add(new HeroButtonEntry
                {
                    HeroId = heroId,
                    HeroPrefab = prefab,
                    Button = button
                });

                // Do not change the prefab or click event in the scene; only map its unique ID.
                if (gameManager.Data != null && !gameManager.Data.Heroes.ContainsKey(heroId) &&
                    !heroId.Equals("Hero_Hero", StringComparison.OrdinalIgnoreCase))
                    Debug.LogWarning($"HeroSelectionUI: '{heroId}' is missing in StreamingAssets Heroes.xml", button);
            }
        }
        Debug.Log($"HeroSelectionUI: Registered {activeHeroes.Count} buttons across {sectionIndex} knowledge areas.", this);
    }

    internal static string ClassFromButton(string name)
    {
        const string prefix = "HeroButton_";
        if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        string nameClass = name.Substring(prefix.Length).Trim();
        switch (nameClass.ToLowerInvariant())
        {
            case "hero": return "Hero";
            case "tank": return "Tank";
            case "mage": return "Mage";
            case "assassin": return "Assassin";
            case "healer": return "Healer";
            case "undead": return "Undead";
            case "druid": return "Druid";
            default: return null;
        }
    }

    internal static string ToIdPart(string name)
    {
        // Only ASCII letters/digits remain in Hero IDs; readable IDs for complex zone names.
        if (name.Equals("Logic & Critical Thinking", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Logic", StringComparison.OrdinalIgnoreCase)) return "Logic";
        if (name.Equals("Art & Culture", StringComparison.OrdinalIgnoreCase)) return "ArtCulture";
        return name.Replace(" ", "").Replace("&", "");
    }

    private static void UpdateSectionTitle(Transform section, string knowledge)
    {
        foreach (Transform child in section)
        {
            if (!child.name.EndsWith("Title", StringComparison.OrdinalIgnoreCase)) continue;
            TMP_Text title = child.GetComponent<TMP_Text>();
            if (title != null) title.text = knowledge;
        }
    }

    private void ToggleHero(HeroButtonEntry hero)
    {
        if (gameManager == null || hero == null || hero.HeroPrefab == null ||
            !gameManager.CanUseHero(hero.HeroId)) return;

        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot slot = gameManager.GetSelectedHero(i);
            if (slot != null && string.Equals(slot.HeroId, hero.HeroId, StringComparison.OrdinalIgnoreCase))
            {
                gameManager.ClearSelectedHero(i);
                return;
            }
        }
        for (int i = 0; i < 3; i++)
        {
            HeroSelectionSlot slot = gameManager.GetSelectedHero(i);
            if (slot != null && slot.Prefab == null)
            {
                gameManager.SetSelectedHero(i, hero.HeroId, hero.HeroPrefab);
                return;
            }
        }
        Debug.Log("HeroSelectionUI: All 3 hero slots are occupied.");
    }

    internal Button TutorialHero()
    {
        foreach (var hero in activeHeroes)
        {
            if (hero?.Button == null || !hero.Button.isActiveAndEnabled ||
                !hero.Button.IsInteractable() || !gameManager.CanUseHero(hero.HeroId)) continue;
            var scroll = hero.Button.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            var rect = (RectTransform)hero.Button.transform;
            if (!scroll || !scroll.viewport || scroll.viewport.rect.Contains(
                scroll.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.center))))
                return hero.Button;
        }
        return null;
    }

    private void RefreshUI()
    {
        if (gameManager == null) return;
        foreach (HeroButtonEntry hero in activeHeroes)
        {
            if (hero == null || hero.Button == null) continue;
            bool isSelected = false;
            for (int i = 0; i < 3; i++)
            {
                HeroSelectionSlot slot = gameManager.GetSelectedHero(i);
                if (slot != null && string.Equals(slot.HeroId, hero.HeroId, StringComparison.OrdinalIgnoreCase))
                {
                    isSelected = true;
                    break;
                }
            }
            Image image = hero.Button.targetGraphic as Image;
            if (image != null) image.color = isSelected ? selectedColor : normalColor;
        }
    }
}
