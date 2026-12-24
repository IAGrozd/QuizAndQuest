using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PortraitPrize : MonoBehaviour
{
    public Image icon, itemIcon;
    public GameObject portraitPanel;
    public RectTransform itemPanel;

    public void Show(Sprite portrait, System.Collections.Generic.List<QuizItemCatalog.Item> items)
    {
        portraitPanel.SetActive(portrait != null);
        icon.sprite = portrait;
        var groups = items.GroupBy(item => item.Id).ToArray();
        var labels = itemPanel.GetComponentsInChildren<TMP_Text>(true);
        labels[0].text = items.Count == 1 ? "Item" : "Items";
        labels[1].gameObject.SetActive(false);
        var frame = (RectTransform)itemIcon.transform.parent;
        for (int i = 0; i < groups.Length; i++)
        {
            var slot = i == 0 ? frame : Instantiate(frame, itemPanel);
            slot.localScale = Vector3.one * (groups.Length == 1 ? .9f : .52f);
            float x = groups.Length == 1 || (groups.Length == 3 && i == 2) ? 0 : (i % 2 == 0 ? -74 : 74);
            float y = groups.Length <= 2 ? -14 : (i < 2 ? 31 : -92);
            slot.anchoredPosition = new Vector2(x, y);
            slot.Find("Item").GetComponent<Image>().sprite = groups[i].First().Icon;
            var count = Instantiate(labels[1], itemPanel);
            count.gameObject.SetActive(true);
            count.rectTransform.anchoredPosition = new Vector2(x, y - (groups.Length == 1 ? 108 : 59));
            count.text = "x" + groups[i].Count();
            count.fontSizeMax = 26;
            count.fontSize = 26;
        }
        if (!portrait) itemPanel.anchoredPosition = portraitPanel.GetComponent<RectTransform>().anchoredPosition;
        gameObject.SetActive(true);
    }
}
