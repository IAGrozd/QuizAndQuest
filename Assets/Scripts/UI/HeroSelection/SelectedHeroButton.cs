using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class SelectedHeroButton : MonoBehaviour
{
    [SerializeField, Range(0, 2)] private int selectionIndex;
    [SerializeField] private Image portrait;
    public int SelectionIndex => selectionIndex;
    private GameManager manager;
    private HeroKnowledgeIcon knowledgeIcon;

    private void Start()
    {
        manager = GameManager.Instance;
        if (manager == null) return;
        knowledgeIcon = GetComponentInChildren<HeroKnowledgeIcon>(true);
        GetComponent<Button>().onClick.AddListener(Remove);
        manager.OnHeroSelectionChanged += Refresh;
        Refresh();
    }

    private void Remove()
    {
        int index = manager.PartyIndexForPortrait(selectionIndex);
        if (index >= 0) manager.ClearSelectedHero(index);
    }

    private void Refresh()
    {
        var hero = manager.GetSelectedHero(manager.PartyIndexForPortrait(selectionIndex));
        Sprite sprite = null;
        HeroDefinition definition = null;
        if (hero?.Prefab != null && !string.IsNullOrEmpty(hero.HeroId) &&
            manager.Data.Heroes.TryGetValue(hero.HeroId, out definition))
            sprite = HeroAvatarLoader.LoadSprite(definition.Avatar);
        if (knowledgeIcon != null) knowledgeIcon.Show(definition);
        portrait.sprite = sprite;
        portrait.enabled = sprite != null;
    }

    private void OnDestroy()
    {
        if (manager != null) manager.OnHeroSelectionChanged -= Refresh;
    }
}
