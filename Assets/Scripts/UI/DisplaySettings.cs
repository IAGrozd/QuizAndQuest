using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class DisplaySettings : MonoBehaviour
{
    [SerializeField] float firstRowY = 24;
    const string WidthKey = "Display.Width", HeightKey = "Display.Height", ModeKey = "Display.Mode";
    static readonly Vector2Int DefaultSize = new(1920, 1080);
    static readonly FullScreenMode[] Modes =
    {
        FullScreenMode.Windowed, FullScreenMode.FullScreenWindow,
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        FullScreenMode.ExclusiveFullScreen,
#endif
    };

    static Vector2Int desktop;
    TMP_Dropdown resolution, mode;
    List<Vector2Int> sizes;

    static Vector2Int DesktopSize()
    {
        // An exclusive mode switch can change the resolution reported by Windows.
        if (Screen.fullScreenMode != FullScreenMode.ExclusiveFullScreen || desktop == default)
        {
            var display = Screen.mainWindowDisplayInfo;
            desktop = new Vector2Int(display.width, display.height);
            if (desktop.x <= 0 || desktop.y <= 0)
                desktop = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
        }
        return desktop;
    }

    static List<Vector2Int> SupportedSizes(FullScreenMode selected)
    {
        var choices = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height));
        if (selected != FullScreenMode.ExclusiveFullScreen)
        {
            var display = DesktopSize();
            var presets = new[] { new Vector2Int(960, 540), new Vector2Int(1280, 720),
                new Vector2Int(1600, 900), DefaultSize, display };
            choices = choices.Concat(presets).Where(s => s.x <= display.x && s.y <= display.y);
        }
        return choices.Distinct().OrderByDescending(s => s.x).ThenByDescending(s => s.y).ToList();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Restore()
    {
        if (Application.isEditor) return;
        desktop = default;
        var display = DesktopSize();
        var selected = (FullScreenMode)PlayerPrefs.GetInt(ModeKey, (int)FullScreenMode.FullScreenWindow);
        if (!Modes.Contains(selected)) selected = FullScreenMode.FullScreenWindow;
        var size = new Vector2Int(PlayerPrefs.GetInt(WidthKey, DefaultSize.x),
            PlayerPrefs.GetInt(HeightKey, DefaultSize.y));
        if (size.x <= 0 || size.y <= 0 || size.x > display.x || size.y > display.y ||
            (selected == FullScreenMode.ExclusiveFullScreen && !SupportedSizes(selected).Contains(size)))
            size = display;
        Screen.SetResolution(size.x, size.y, selected);
    }

    void Awake()
    {
        var wood = Resources.Load<Sprite>("EnemyTooltipFrame");
        resolution = Row("Resolution", firstRowY, wood);
        mode = Row("Mode", firstRowY - 66, wood);
        mode.AddOptions(Modes.Select(m => m switch
        {
            FullScreenMode.Windowed => "Windowed",
            FullScreenMode.FullScreenWindow => "Borderless Window",
            _ => "Fullscreen"
        }).ToList());
        resolution.onValueChanged.AddListener(index => Apply(sizes[index], Modes[mode.value]));
        mode.onValueChanged.AddListener(index =>
        {
            var selected = Modes[index];
            var size = selected == FullScreenMode.Windowed ? sizes[resolution.value] : DesktopSize();
            RefreshSizes(selected, size);
            Apply(sizes[resolution.value], selected);
        });
    }

    void OnEnable()
    {
        QuestTutorial.SettingsVisible(true);
        mode.SetValueWithoutNotify(Mathf.Max(0, Array.IndexOf(Modes, Screen.fullScreenMode)));
        RefreshSizes(Modes[mode.value], new Vector2Int(Screen.width, Screen.height));
    }

    void OnDisable() => QuestTutorial.SettingsVisible(false);

    void RefreshSizes(FullScreenMode selected, Vector2Int size)
    {
        sizes = SupportedSizes(selected);
        if (!sizes.Contains(size))
        {
            if (selected == FullScreenMode.ExclusiveFullScreen && sizes.Count > 0)
                size = sizes.OrderBy(s => (s - size).sqrMagnitude).First();
            else sizes.Insert(0, size);
        }
        resolution.ClearOptions();
        resolution.AddOptions(sizes.Select(s => $"{s.x} x {s.y}").ToList());
        resolution.SetValueWithoutNotify(sizes.IndexOf(size));
    }

    static void Apply(Vector2Int size, FullScreenMode selected)
    {
        if (Application.isEditor) return;
        Screen.SetResolution(size.x, size.y, selected);
        PlayerPrefs.SetInt(WidthKey, size.x);
        PlayerPrefs.SetInt(HeightKey, size.y);
        PlayerPrefs.SetInt(ModeKey, (int)selected);
        PlayerPrefs.Save();
    }

    static readonly Color32 Gold = new(255, 211, 121, 255);
    static readonly Color32 Ivory = new(255, 243, 204, 255);

    TMP_Dropdown Row(string title, float y, Sprite wood)
    {
        var row = new GameObject(title, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        row.transform.SetParent(transform, false);
        row.rectTransform.sizeDelta = new Vector2(488, 62);
        row.rectTransform.anchoredPosition = new Vector2(0, y);
        row.sprite = wood;
        row.type = Image.Type.Sliced;
        row.pixelsPerUnitMultiplier = 1.7f;
        row.color = new Color32(148, 105, 78, 255);
        Label(row.transform, title, -157, 162, Gold);

        var root = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources
            { standard = wood, background = wood });
        root.name = title + " dropdown";
        var rect = (RectTransform)root.transform;
        rect.SetParent(row.transform, false);
        rect.sizeDelta = new Vector2(308, 54);
        rect.anchoredPosition = new Vector2(82, 0);
        var field = root.GetComponent<TMP_Dropdown>();
        field.ClearOptions();
        field.alphaFadeSpeed = 0;
        var background = root.GetComponent<Image>();
        background.pixelsPerUnitMultiplier = 2;
        background.color = new Color32(118, 80, 57, 255);
        var colors = field.colors;
        colors.highlightedColor = colors.selectedColor = new Color(1.4f, 1.35f, 1.15f);
        colors.pressedColor = new Color(.8f, .8f, .8f);
        field.colors = colors;
        Style(field.captionText, Ivory);
        field.captionText.rectTransform.offsetMax = new Vector2(-40, -4);
        rect.Find("Arrow").gameObject.SetActive(false);
        Label(rect, ">", 128, 40, Gold).localRotation = Quaternion.Euler(0, 0, -90);

        var list = field.template.GetComponent<ScrollRect>();
        field.template.sizeDelta = new Vector2(0, 252);
        field.template.GetComponent<Image>().color = new Color32(103, 70, 50, 255);
        list.scrollSensitivity = 48;
        list.content.sizeDelta = new Vector2(0, 60);
        var toggle = field.itemText.GetComponentInParent<Toggle>(true);
        ((RectTransform)toggle.transform).sizeDelta = new Vector2(0, 48);
        toggle.targetGraphic.color = Color.white;
        colors.normalColor = new Color32(72, 37, 19, 255);
        colors.highlightedColor = colors.selectedColor = new Color32(133, 74, 30, 255);
        colors.pressedColor = new Color32(98, 50, 19, 255);
        colors.fadeDuration = 0;
        toggle.colors = colors;
        toggle.graphic.color = Gold;
        toggle.graphic.rectTransform.sizeDelta = new Vector2(10, 10);
        toggle.graphic.rectTransform.anchoredPosition = new Vector2(15, 0);
        toggle.graphic.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        Style(field.itemText, Ivory);
        list.verticalScrollbar.GetComponent<Image>().color = new Color32(76, 46, 28, 255);
        list.verticalScrollbar.targetGraphic.color = Gold;
        return field;
    }

    static RectTransform Label(Transform parent, string title, float x, float width, Color color)
    {
        var label = new GameObject(title, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.rectTransform.sizeDelta = new Vector2(width, 44);
        label.rectTransform.anchoredPosition = new Vector2(x, 0);
        label.text = title;
        Style(label, color);
        return label.rectTransform;
    }

    static void Style(TMP_Text label, Color color)
    {
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.fontSize = 23;
        label.color = color;
    }
}
