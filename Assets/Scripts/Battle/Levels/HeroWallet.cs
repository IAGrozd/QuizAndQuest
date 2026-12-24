using System;
using System.Collections.Generic;
using System.Xml;
using UnityEngine;

public sealed partial class LevelProgressSystem
{
    [Header("Hero prices in crystals")]
    [Min(1)] public int tankPrice = 20, assassinPrice = 20, magePrice = 25,
        healerPrice = 25, undeadPrice = 30, druidPrice = 30;
    readonly List<string> islandNames = new List<string>();
    readonly Dictionary<string,string> firstLevels = new Dictionary<string,string>();
    readonly HashSet<string> purchased = new HashSet<string>();
    public IReadOnlyList<string> IslandNames => islandNames;
    public int Crystals { get; private set; }
    public int ChestCrystals { get; private set; }
    public bool HasChest => ChestCrystals > 0;
    public event Action WalletChanged;

    public bool Reached(string knowledge)
    {
        if (!IsReady || string.IsNullOrEmpty(knowledge)) return false;
        string zone = knowledge.Replace(" & ", "").ToLowerInvariant();
        if (!firstLevels.TryGetValue(zone, out string first)) return false;
        if (TestAccess) return true;
        // Walk only the main path. Side levels are optional.
        for (string id = levels[first].Requires; !string.IsNullOrEmpty(id); id = levels[id].Requires)
            if (!completed.Contains(id)) return false;
        return true;
    }

    public int Price(HeroDefinition hero)
    {
        switch (hero.Class)
        {
            case "Hero": return 0;
            case "Tank": return tankPrice;
            case "Assassin": return assassinPrice;
            case "Mage": return magePrice;
            case "Healer": return healerPrice;
            case "Undead": return undeadPrice;
            default: return druidPrice;
        }
    }

    public bool CanPlay(HeroDefinition hero) => hero != null && Reached(hero.Knowledge)
        && (TestAccess || hero.Class == "Hero" || purchased.Contains(hero.Id));

    public bool Buy(HeroDefinition hero)
    {
        if (hero == null || !Reached(hero.Knowledge) || CanPlay(hero)) return false;
        int cost = Price(hero);
        if (cost < 1 || Crystals < cost) return false;
        Crystals -= cost;
        purchased.Add(hero.Id);
        if (!TrySaveProgress())
        {
            purchased.Remove(hero.Id);
            Crystals += cost;
            return false;
        }
        WalletChanged?.Invoke();
        return true;
    }

    public bool Win(string key, IEnumerable<HeroDefinition> heroes, out HeroDefinition reward)
    {
        reward = null;
        if (HasChest || !CanStart(key)) return false;
        LevelInfo node = levels[key];
        if (node.Kind == "Side")
        {
            var candidates = new List<HeroDefinition>();
            foreach (var hero in heroes)
                if (hero.Knowledge == node.Knowledge && hero.Class != "Hero" && !purchased.Contains(hero.Id))
                    candidates.Add(hero);

            if (candidates.Count > 0)
            {
                var hero = candidates[UnityEngine.Random.Range(0, candidates.Count)];
                purchased.Add(hero.Id);
                // Commit the hero and the one-time completion in the same save.
                if (!CompleteLevel(key))
                {
                    purchased.Remove(hero.Id);
                    return false;
                }
                reward = hero;
                WalletChanged?.Invoke();
                return true;
            }
        }

        chestId = Guid.NewGuid().ToString("N");
        bool repeat = completed.Contains(key);
        ChestCrystals = node.MainNumber == 1 ? UnityEngine.Random.Range(25,31) :
            repeat ? UnityEngine.Random.Range(7,14) : UnityEngine.Random.Range(20,31);
        if (repeat ? TrySaveProgress() : CompleteLevel(key)) return true;
        ChestCrystals = 0;
        return false;
    }

    [Header("Enemy portrait chance per chest")]
    [Range(0,1)] public float portraitChance = .25f;
    readonly HashSet<string> enemyPortraits = new();
    public string PlayerName { get; private set; } = "John";
    public string PortraitId { get; private set; } = "Hero_Knight";
    public Sprite LastPortraitDrop { get; private set; }

    public bool OwnsPortrait(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (enemyPortraits.Contains(id)) return true;
        var data = GameManager.Instance?.Data;
        if (data == null) return false;
        foreach (var hero in data.Heroes.Values)
            if (HeroAvatarLoader.ProfileId(hero.Avatar) == id) return CanPlay(hero);
        return false;
    }

    public bool EditProfile(string name, string portrait)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 20 || !OwnsPortrait(portrait)) return false;
        string oldName = PlayerName, oldPortrait = PortraitId;
        PlayerName = name;
        PortraitId = portrait;
        if (!TrySaveProgress())
        {
            PlayerName = oldName;
            PortraitId = oldPortrait;
            return false;
        }
        WalletChanged?.Invoke();
        return true;
    }

    string chestId;
    public List<QuizItemCatalog.Item> LastItemDrops { get; private set; }

    public bool Claim()
    {
        if (!HasChest) return false;
        // Older pending chests need a persistent ID before the inventory is modified.
        if (string.IsNullOrEmpty(chestId))
        {
            chestId = Guid.NewGuid().ToString("N");
            if (!TrySaveProgress()) { chestId = null; return false; }
        }
        LastItemDrops = QuizItemBootstrap.Ensure()?.GrantChestItems(chestId);
        if (LastItemDrops == null) return false;
        LastPortraitDrop = null;
        if (portraitChance >= 1 || UnityEngine.Random.value < portraitChance)
        {
            var pool = new List<Sprite>();
            foreach (var icon in Resources.LoadAll<Sprite>("Enemies/Avatars"))
                if (!enemyPortraits.Contains(icon.name)) pool.Add(icon);
            if (pool.Count > 0)
            {
                LastPortraitDrop = pool[UnityEngine.Random.Range(0, pool.Count)];
                enemyPortraits.Add(LastPortraitDrop.name);
            }
        }
        int gems = ChestCrystals;
        Crystals += gems;
        ChestCrystals = 0;
        if (!TrySaveProgress())
        {
            if (LastPortraitDrop) enemyPortraits.Remove(LastPortraitDrop.name);
            LastPortraitDrop = null;
            Crystals -= gems;
            ChestCrystals = gems;
            return false;
        }
        WalletChanged?.Invoke();
        return true;
    }

    void ResetWallet()
    {
        purchased.Clear();
        enemyPortraits.Clear();
        chestId = null;
        LastItemDrops = null;
        LastPortraitDrop = null;
        PlayerName = "John";
        PortraitId = "Hero_Knight";
        Crystals = ChestCrystals = 0;
        WalletChanged?.Invoke();
    }

    void ReadWallet(XmlElement root)
    {
        var wallet = root["Wallet"];
        if (wallet == null) return;
        int Number(string name) => int.TryParse(wallet.GetAttribute(name), out int n) ? Mathf.Max(0,n) : 0;
        purchased.Clear();
        enemyPortraits.Clear();
        PlayerName = wallet.HasAttribute("Name") ? wallet.GetAttribute("Name") : "John";
        PortraitId = wallet.HasAttribute("Portrait") ? wallet.GetAttribute("Portrait") : "Hero_Knight";
        foreach (XmlElement icon in wallet.SelectNodes("EnemyIcon")) enemyPortraits.Add(icon.GetAttribute("Id"));
        Crystals = Number("Crystals");
        chestId = wallet.GetAttribute("ChestId");
        ChestCrystals = Number("ChestCrystals");
        foreach (XmlElement hero in wallet.SelectNodes("Hero")) purchased.Add(hero.GetAttribute("Id"));
    }

    void WriteWallet(XmlElement root)
    {
        var wallet = root.OwnerDocument.CreateElement("Wallet");
        root.AppendChild(wallet);
        wallet.SetAttribute("Name", PlayerName);
        wallet.SetAttribute("Portrait", PortraitId);
        foreach (var id in enemyPortraits)
        {
            var icon = root.OwnerDocument.CreateElement("EnemyIcon");
            icon.SetAttribute("Id", id);
            wallet.AppendChild(icon);
        }
        wallet.SetAttribute("Crystals", Crystals.ToString());
        if (HasChest) wallet.SetAttribute("ChestId", chestId ?? "");
        wallet.SetAttribute("ChestCrystals", ChestCrystals.ToString());
        foreach (string id in purchased)
        {
            var hero = root.OwnerDocument.CreateElement("Hero");
            hero.SetAttribute("Id", id);
            wallet.AppendChild(hero);
        }
    }
}
