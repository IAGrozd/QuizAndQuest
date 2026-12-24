using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using static RewardArt;

public class VictoryChest : MonoBehaviour
{
    LevelProgressSystem progress;
    [SerializeField] RewardArt chest, rays;
    [SerializeField] TMP_Text prompt;
    [SerializeField] GameObject rewards;
    [SerializeField] TMP_Text amount;
    [SerializeField] Image itemTemplate;
    [SerializeField] Button back;
    [Header("Opening")]
    [SerializeField, Min(1)] int requiredTaps = 4;
    [SerializeField, Min(.1f)] float tapWindow = .9f;
    [SerializeField] float rotationSpeed = 10;
    [SerializeField, Min(0)] float pulse = .025f;
    [SerializeField, Min(0)] float tapScale = .13f;
    [SerializeField, Min(0)] float shakeDegrees = 9;
    Vector3 baseScale;
    Quaternion baseRotation;
    string initialPrompt;
    float lastTap=-10;
    int taps;
    public static GameObject CreateOverlay(string name = "Victory")
    {
        var root=new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=root.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=5000;
        var scaler=root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1920,1080);
        scaler.matchWidthOrHeight=.5f;
        var overlay=Make<Image>(root.transform,"Backdrop",0,0,0,0);
        overlay.rectTransform.anchorMin=Vector2.zero;
        overlay.rectTransform.anchorMax=Vector2.one;
        overlay.color=Tint(0x100d22,213); overlay.raycastTarget=true;
        return root;
    }

    public static void ShowHero(HeroDefinition hero)
    {
        QuestTutorial.Reward(true);
        var root = CreateOverlay().transform;
        Art(root, Shape.Rays, 0, 60, 920);
        Label(root, "HERO UNLOCKED", 0, 355, 1160, 128, 94).color = Tint(0xffd66d);
        var portrait = Make<Image>(root, "Hero", 0, 75, 348, 348);
        portrait.sprite = HeroAvatarLoader.LoadSprite(hero.Avatar);
        portrait.preserveAspect = true;
        portrait.enabled = portrait.sprite != null;
        Label(root, hero.Knowledge + "  -  " + hero.Class, 0, -184, 940, 90, 60);
        AddReturnButton(root);
    }

    public static void Show(LevelProgressSystem wallet)
    {
        if(!wallet.HasChest || FindAnyObjectByType<VictoryChest>()) return;
        var prefab = Resources.Load<VictoryChest>("UI/VictoryChest");
        var view = Instantiate(prefab);
        view.progress = wallet;
        QuestTutorial.Reward(false);
        QuestTutorial.Point(marker => marker.Mark(view.chest));
    }

    void Awake()
    {
        baseScale = chest.transform.localScale;
        baseRotation = chest.transform.localRotation;
        initialPrompt = prompt.text;
        rewards.SetActive(false);
        itemTemplate.gameObject.SetActive(false);
        chest.GetComponent<Button>().onClick.AddListener(Tap);
        back.onClick.AddListener(() => SceneManager.LoadScene("SampleScene"));
    }
    void Update()
    {
        float age=Time.unscaledTime-lastTap;
        if (rays) rays.transform.Rotate(0,0,Time.unscaledDeltaTime*rotationSpeed);
        if(taps>0 && !chest.open && age>tapWindow)
        {
            taps=0;
            prompt.text=initialPrompt;
        }
        float bump=Mathf.Max(0,1-age*4);
        chest.transform.localScale=baseScale*(1+pulse*Mathf.Sin(Time.unscaledTime*4)+tapScale*bump);
        chest.transform.localRotation=baseRotation*Quaternion.Euler(0,0,Mathf.Sin(age*38)*bump*shakeDegrees);
    }
    void Tap()
    {
        if(chest.open || !progress) return;
        if(Time.unscaledTime-lastTap>tapWindow) taps=0;
        lastTap=Time.unscaledTime;
        if(++taps<requiredTaps)
        {
            GameSounds.Play(GameSounds.Bank?.Chest);
            prompt.text=$"Keep tapping!   {taps} / {requiredTaps}";
            return;
        }
        int gems=progress.ChestCrystals;
        if(!progress.Claim())
        {
            taps=0;
            prompt.text="Save failed. Tap to retry.";
            return;
        }
        Reveal(gems);
        QuestTutorial.Claimed();
        QuestTutorial.Point(marker => marker.Mark(back));
        GameSounds.Play(GameSounds.Bank?.Reward);
    }

    void Reveal(int gems)
    {
        var prize = FindAnyObjectByType<PortraitPrize>(FindObjectsInactive.Include);
        if (prize) prize.Show(progress.LastPortraitDrop, progress.LastItemDrops);
        chest.open=true;
        chest.SetVerticesDirty();
        chest.gameObject.GetComponent<Button>().enabled=false;
        prompt.gameObject.SetActive(false);
        rewards.SetActive(true);
        amount.text = "+" + gems;
        if (!prize)
        {
            var items = progress.LastItemDrops;
            foreach (var item in items)
            {
                var icon = Instantiate(itemTemplate, itemTemplate.transform.parent);
                icon.sprite = item.Icon;
                icon.gameObject.SetActive(true);
            }
        }
    }

    static void AddReturnButton(Transform parent)
    {
        var frame=Make<Image>(parent,"Return to lobby",0,-338,468,94);
        frame.color=Tint(0xffca63); frame.raycastTarget=true;
        Make<Image>(frame.transform,"Inset",0,0,458,84).color=Tint(0x75351e);
        Label(frame.transform,"Return to lobby",0,0,430,76,46);
        var back=frame.gameObject.AddComponent<Button>();
        back.targetGraphic=frame;
        QuestTutorial.Point(marker => marker.Mark(back));
        back.onClick.AddListener(()=>SceneManager.LoadScene("SampleScene"));
    }
}
