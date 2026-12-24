using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PlayerProfileView : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        [Tooltip("Stable save ID. Change the Icon sprite to replace the artwork.")]
        public string portraitId;
        public Button button;
        public Image icon;
        public GameObject padlock;
        public Image rim;
    }

    public Entry[] entries;
    public Button heroesTab, enemiesTab;
    public ScrollRect heroesPage;
    public GameObject enemiesPage;
    public Color activeTab, inactiveTab;
    public GameObject gallery, rename;
    public Button closeGallery, cancel, save;
    public TMP_InputField input;
    public TMP_Text message, collection;
    public Color selected, normal;
    LevelProgressSystem progress;
    Image avatar;
    CircularPortrait portraitCrop;
    TMP_Text player;

    public void Bind(RectTransform tab, LevelProgressSystem wallet)
    {
        progress = wallet;
        avatar = tab.Find("AvatarImage").GetComponent<Image>();
        portraitCrop = avatar.GetComponent<CircularPortrait>() ?? avatar.gameObject.AddComponent<CircularPortrait>();
        player = tab.Find("PlayerName/Name").GetComponent<TMP_Text>();
        avatar.GetComponent<Button>().onClick.AddListener(() => Open(true));
        player.transform.parent.GetComponent<Button>().onClick.AddListener(() => Open(false));
        foreach (var e in entries)
        {
            e.button.onClick.AddListener(() =>
            {
                if (progress.EditProfile(progress.PlayerName, e.portraitId)) Close();
                else collection.text = "Could not save. Try again.";
            });
        }
        heroesTab.onClick.AddListener(() => ShowPage(true));
        enemiesTab.onClick.AddListener(() => ShowPage(false));
        closeGallery.onClick.AddListener(Close);
        cancel.onClick.AddListener(Close);
        save.onClick.AddListener(ApplyName);
        input.onSubmit.AddListener(_ => ApplyName());
        Close();
    }

    public void Refresh()
    {
        player.text = progress.PlayerName;
        bool heroes = heroesPage.gameObject.activeSelf;
        int count = 0, total = 0;
        foreach (var e in entries)
        {
            string id = e.portraitId;
            bool owned = progress.OwnsPortrait(id);
            if (heroes == e.rim.transform.IsChildOf(heroesPage.transform))
            {
                total++;
                if (owned) count++;
            }
            bool current = owned && id == progress.PortraitId;
            if (current)
            {
                avatar.sprite = e.icon.sprite;
                portraitCrop.enabled = e.rim.transform.IsChildOf(enemiesPage.transform);
            }
            e.button.interactable = owned;
            e.padlock.SetActive(!owned);
            e.rim.color = current ? selected : normal;
        }
        collection.text = count + " / " + total + " unlocked";
    }

    void ShowPage(bool heroes)
    {
        heroesPage.gameObject.SetActive(heroes);
        enemiesPage.SetActive(!heroes);
        heroesTab.image.color = heroes ? activeTab : inactiveTab;
        enemiesTab.image.color = heroes ? inactiveTab : activeTab;
        Refresh();
    }

    void Open(bool icons)
    {
        gallery.SetActive(icons);
        rename.SetActive(!icons);
        gameObject.SetActive(true);
        if (icons)
        {
            var current = System.Array.Find(entries, e => e.portraitId == progress.PortraitId);
            bool heroes = current == null || current.rim.transform.IsChildOf(heroesPage.transform);
            ShowPage(heroes);
            if (heroes)
            {
                Canvas.ForceUpdateCanvases();
                heroesPage.StopMovement();
                var content = heroesPage.content;
                float range = content.rect.height - heroesPage.viewport.rect.height;
                float y = current == null ? 0 : -content.InverseTransformPoint(current.rim.transform.position).y;
                heroesPage.verticalNormalizedPosition = range <= 0 ? 1 :
                    1 - Mathf.Clamp01((y - heroesPage.viewport.rect.height / 2) / range);
            }
        }
        else
        {
            message.text = "Enter up to 20 characters";
            input.SetTextWithoutNotify(progress.PlayerName);
            input.ActivateInputField();
        }
    }

    void ApplyName()
    {
        if (string.IsNullOrWhiteSpace(input.text)) message.text = "Enter a name";
        else if (progress.EditProfile(input.text, progress.PortraitId)) Close();
        else message.text = "Could not save. Try again.";
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    void Close() => gameObject.SetActive(false);
}
