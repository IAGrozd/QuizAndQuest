using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class QuestTutorial : MonoBehaviour
{
    // Carry the opt-in across levels, never across game launches.
    static bool running;
    Sprite wood;
    static QuestTutorial guide;
    RectTransform card;
    Text heading, body, exitLabel;
    GameManager manager;
    bool answered, defended, reward;
    string partyTip;
    Font font;
    TutorialFocus focus;
    Selectable[] controls = new Selectable[64];
    float nextScan;
    Button menuTarget;
    bool hasParty, battle;

    public static void Point(System.Action<TutorialFocus> collect)
    {
        if (guide && guide.card.gameObject.activeSelf) guide.focus.collect = collect;
    }

    void MenuTarget(TutorialFocus marker)
    {
        if (!menuTarget || !menuTarget.isActiveAndEnabled || Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + .15f;
            menuTarget = null;
            if (controls.Length < Selectable.allSelectableCount)
                controls = new Selectable[Selectable.allSelectableCount + 32];
            int n = Selectable.AllSelectablesNoAlloc(controls);
            Button back = null;
            for (int i=0; i<n; i++)
            {
                if (!(controls[i] is Button b) || !b.IsInteractable()) continue;
                if (b.name == "BackToMainMenu") back = b;
                if (b.name == (hasParty ? "PlayButton" : "HeroesButton")) menuTarget = b;
            }
            // A visible main menu takes priority over any underlying selection panel.
            if (menuTarget) back = null;
            if (back && hasParty) menuTarget = back;
            if (back && !hasParty)
            {
                var roster = FindAnyObjectByType<HeroSelectionUI>();
                menuTarget = roster ? roster.TutorialHero() : back;
                if (!menuTarget) menuTarget = back;
            }
            body.text = !back ? partyTip : menuTarget == back
                ? (hasParty ? "Your team is ready. Use the arrow to return to the menu, then press Play."
                            : "Return to the menu and open Heroes to choose your team.")
                : "Select the highlighted hero. A lock means you need to unlock that hero first.";
        }
        marker.Mark(menuTarget);
    }

    void LevelTarget(TutorialFocus marker)
    {
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + .25f;
            menuTarget = null;
            foreach (var level in FindObjectsByType<LevelButtonUI>())
            {
                var button = level.GetComponent<Button>();
                if (!button.IsInteractable()) continue;
                menuTarget = button;
                if (level.IsFirstLevel) break;
            }
        }
        marker.Mark(menuTarget);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        running = false;
        guide = null;
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        bool menu = scene.name == "SampleScene";
        if (!running || !(menu || scene.name == "LevelPath" || scene.name.StartsWith("Map_"))) return;
        guide = new GameObject("Quest tutorial", typeof(Canvas)).AddComponent<QuestTutorial>();
        guide.battle = scene.name.StartsWith("Map_");
        guide.Build();
        if (menu) guide.StartCoroutine(guide.Menu());
        else if (scene.name == "LevelPath")
        {
            guide.Hint("02   /   Choose a level", "Select an unlocked level. Start with level 1 in English on your first adventure.");
            Point(guide.LevelTarget);
        }
    }

    System.Collections.IEnumerator Menu()
    {
        yield return null;
        manager = GameManager.Instance;
        if (!manager) yield break;
        manager.OnHeroSelectionChanged += Party;
        Party();
    }

    void OnDestroy()
    {
        if (manager) manager.OnHeroSelectionChanged -= Party;
        if (guide == this) guide = null;
    }

    void Party()
    {
        if (!running || reward) return;
        int count = 0;
        for (int i = 0; i < 3; i++)
            if (manager.GetSelectedHero(i)?.Prefab != null) count++;
        string tip = "Open Heroes and select an unlocked portrait. You need at least one hero to play.";
        if (count > 0)
        {
            bool damage = PartySynergy.SharedValue(manager, true) != null;
            bool mana = PartySynergy.SharedValue(manager, false) != null;
            tip = damage || mana
                ? "Synergy active! " + (damage ? $"+{PartySynergy.DamageBonus}% damage. " : "") +
                  (mana ? "+20% max mana. " : "") + "Keep all three alive. Press Play."
                : "Press Play to continue. Optional: match three heroes by class for extra damage or by subject for more mana.";
        }
        Hint($"01   /   Your team   {count}/3", tip);
        partyTip = tip;
        hasParty = count > 0;
        nextScan = 0;
        Point(MenuTarget);
    }

    public static void Combat(string title, string tip, bool defense = false)
    {
        if (guide && !guide.reward && !(defense ? guide.defended : guide.answered))
            guide.Hint(title, tip);
    }

    public static void HideCombat(bool completedAttack = false, bool completedDefense = false)
    {
        if (!guide || guide.reward) return;
        if (completedAttack) guide.answered = true;
        if (completedDefense) guide.defended = true;
        guide.card.gameObject.SetActive(false);
        guide.focus.gameObject.SetActive(false);
    }

    public static void Reward(bool hero)
    {
        if (!guide || !running) return;
        guide.reward = true;
        guide.Hint("06   /   Victory!", hero
            ? "Your new hero is ready. Open Heroes in the main menu to add them to your team."
            : "Tap the chest quickly several times to collect your rewards.");
        guide.exitLabel.text = "Done";
        running = false;
    }

    public static void Claimed()
    {
        if (guide && guide.reward)
            guide.body.text = "Rewards collected! Return to the menu and press Play to explore the next level.";
    }

    void Hint(string title, string tip)
    {
        if (!running) return;
        heading.text = title;
        focus.collect = null;
        focus.gameObject.SetActive(true);
        body.text = tip;
        card.gameObject.SetActive(true);
    }

    void Build()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 6000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        scaler.matchWidthOrHeight = battle ? 0 : .35f;
        gameObject.AddComponent<GraphicRaycaster>();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        focus = Box<TutorialFocus>(transform,"Tutorial pointer",0,0,0,0);
        focus.rectTransform.anchorMin = Vector2.zero;
        focus.rectTransform.anchorMax = Vector2.one;
        focus.avoidCard = AvoidCard;
        focus.gameObject.SetActive(false);
        wood = Resources.Load<Sprite>("EnemyTooltipFrame");
        var panel = Plank(transform,"Guide",0,0,560,184);
        card = panel.rectTransform;
        panel.color = new Color(.46f,.36f,.31f);
        Box<Image>(card,"Brass divider",25,68,510,2).color = new Color(1,.72f,.32f,.72f);
        heading = Label(card,24,14,302,46,26);
        heading.color = new Color(1,.83f,.48f);
        heading.fontStyle = FontStyle.Bold;
        body = Label(card,25,73,510,96,23);
        body.color = new Color(1,.95f,.81f);
        var move = Control(card,"Move",334,13);
        move.onClick.AddListener(() => Place(card.pivot.x == 0));
        var close = Control(card,"Skip",440,13);
        exitLabel = close.GetComponentInChildren<Text>();
        close.onClick.AddListener(() => {
            running = false;
            focus.gameObject.SetActive(false);
            card.gameObject.SetActive(false);
        });
        Place(battle);
        card.gameObject.SetActive(false);
    }

    public static void Replay()
    {
        if (!GameManager.Instance) return;
        running = true;
        if (!guide)
        {
            Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
            return;
        }
        guide.reward = false;
        guide.exitLabel.text = "Skip";
        guide.Party();
    }

    public static void SettingsVisible(bool visible)
    {
        if (guide) guide.gameObject.SetActive(!visible);
    }

    // Both battle canvases use the same 1920-wide reference space.
    public static float TurnOrderOffset(float halfWidth)
    {
        if (!guide || !guide.battle || !guide.card || !guide.card.gameObject.activeInHierarchy)
            return 0;
        var bounds = guide.card;
        float gap = halfWidth + 24;
        return bounds.pivot.x == 1
            ? Mathf.Min(0, bounds.localPosition.x - bounds.rect.width - gap)
            : Mathf.Max(0, bounds.localPosition.x + bounds.rect.width + gap);
    }

    void AvoidCard(Rect target)
    {
        var area = focus.rectTransform.rect;
        if (target.yMax < area.yMax - card.rect.height - 32) return;
        float margin = card.rect.width + 38;
        if (target.xMin < area.xMin + margin && target.xMax < area.xMax - margin) Place(true);
        else if (target.xMax > area.xMax - margin && target.xMin > area.xMin + margin) Place(false);
    }

    void Place(bool right)
    {
        if (card.anchoredPosition.y == -16 && (card.pivot.x == 1) == right) return;
        card.pivot = new Vector2(right ? 1 : 0, 1);
        // The battle HUD scales with screen width (1920 units). Reserve the HP column and gear.
        float anchor = battle ? (right ? 1f - 88f / 1920 : 210f / 1920) : card.pivot.x;
        card.anchorMin = card.anchorMax = new Vector2(anchor, 1);
        card.anchoredPosition = new Vector2(right ? -18 : 18, -16);
    }

    T Box<T>(Transform parent,string label,float x,float y,float width,float height) where T : Graphic
    {
        var g = new GameObject(label,typeof(RectTransform)).AddComponent<T>();
        var r = g.rectTransform;
        r.SetParent(parent,false);
        r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
        r.anchoredPosition = new Vector2(x,-y);
        r.sizeDelta = new Vector2(width,height);
        g.raycastTarget = false;
        return g;
    }

    Text Label(Transform parent,float x,float y,float w,float h,int size)
    {
        var t = Box<Text>(parent,"Text",x,y,w,h);
        t.font = font;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleLeft;
        return t;
    }

    Image Plank(Transform parent,string label,float x,float y,float width,float height)
    {
        var image = Box<Image>(parent,label,x,y,width,height);
        image.sprite = wood;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1.65f;
        var shadow = image.gameObject.AddComponent<Shadow>();
        shadow.effectDistance = new Vector2(2,-4);
        shadow.effectColor = new Color(.09f,.035f,.01f,.68f);
        return image;
    }

    Button Control(Transform parent,string caption,float x,float y)
    {
        var bg = Plank(parent,caption,x,y,98,48);
        bg.raycastTarget = true;
        var button = bg.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        var t = Label(bg.transform,0,0,98,48,22);
        t.fontStyle = FontStyle.Bold;
        t.color = new Color(.2f,.075f,.025f);
        t.alignment = TextAnchor.MiddleCenter;
        t.text = caption;
        return button;
    }
}
