using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static RewardArt;

public class HeroShop : MonoBehaviour
{
    LevelProgressSystem progress;
    PlayerProfileView profile;
    readonly List<(HeroDefinition hero, HeroLockView view)> cards = new();
    TMP_Text gems, shopGems;
    public void Bind(GameManager manager,List<HeroSelectionUI.HeroButtonEntry> entries)
    {
        progress=manager.Progress;
        foreach(var entry in entries)
        {
            if(!entry.Button || !manager.Data.Heroes.TryGetValue(entry.HeroId,out var hero)) continue;
            var view = entry.Button.GetComponentInChildren<HeroLockView>(true);
            if (!view)
            {
                Debug.LogError($"Missing lock for {hero.Id}", entry.Button);
                continue;
            }
            view.Bind(progress, hero);
            cards.Add((hero, view));
        }
        foreach(var r in transform.root.GetComponentsInChildren<RectTransform>(true))
        {
            if(r.name=="ShopCrystalCount") shopGems=r.GetComponent<TMP_Text>();
            if(r.name=="ProfileInfoTab")
            {
                var journal = FindAnyObjectByType<QuestionJournal>(FindObjectsInactive.Include);
                if (journal) journal.Bind(r, progress);
                profile = FindAnyObjectByType<PlayerProfileView>(FindObjectsInactive.Include);
                if (profile) profile.Bind(r, progress);
                gems=r.Find("CrystalCount").GetComponent<TMP_Text>();
            }
        }
        progress.WalletChanged+=Refresh;
        Refresh();
        if(progress.HasChest) VictoryChest.Show(progress);
    }
    void Refresh()
    {
        if (profile) profile.Refresh();
        if(shopGems) shopGems.text=progress.Crystals.ToString();
        if(gems) gems.text=progress.Crystals.ToString();
        foreach(var card in cards) card.view.Refresh(progress, card.hero);
    }
    void OnDestroy()
    {
        if(progress) progress.WalletChanged-=Refresh;
    }
}
