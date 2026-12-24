using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Q = BattleQuestionBank.Question;

public sealed class QuestionJournal : MonoBehaviour
{
    [Header("Navigation in island order")]
    public Button closeButton;
    public Image[] tabs;
    public Image[] filters;
    public Color selectedTab = RewardArt.Tint(0xffce56);
    public Color correctColor = RewardArt.Tint(0x197358);
    public Color incorrectColor = RewardArt.Tint(0xa13c42);
    [Header("Question list")]
    public ScrollRect scroll;
    public RectTransform[] levels;
    public TMP_Text[] counts;
    public QuestionHover template;
    [Min(0)] public float rowGap = 14;
    [Header("Answer preview (hidden until hover during play)")]
    public RectTransform tip;
    public TMP_Text answer, reason;

    LevelProgressSystem progress;
    GameObject main;
    RectTransform page;
    readonly List<QuestionHover> activeRows = new();
    readonly Dictionary<string,string> notes = new();
    readonly Dictionary<string,List<Q>> banks = new();
    Color[] tabColors, filterColors;
    Vector2[] origins;
    Vector2 tipOffset, rowOffset;
    int area;
    bool correct;

    public void Bind(RectTransform profile, LevelProgressSystem save)
    {
        progress = save;
        main = profile.parent.gameObject;
        while (main.name != "MainPanel" && main.transform.parent) main = main.transform.parent.gameObject;
        if (main.name != "MainPanel") return;
        page = (RectTransform)transform;
        gameObject.SetActive(false);
        profile.Find("JournalButton").GetComponent<Button>().onClick.AddListener(Open);
        closeButton.onClick.AddListener(Close);
        origins = levels.Select(r => r.anchoredPosition).ToArray();
        tipOffset = tip.anchoredPosition;
        rowOffset = ((RectTransform)template.transform).anchoredPosition - origins[0];
        tabColors = tabs.Select(i => i.color).ToArray();
        filterColors = filters.Select(i => i.color).ToArray();
        template.gameObject.SetActive(false);
        for (int i=0; i<tabs.Length; ++i)
        {
            int index=i;
            tabs[i].GetComponent<Button>().onClick.AddListener(()=>{area=index; Refresh();});
        }
        filters[0].GetComponent<Button>().onClick.AddListener(()=>{correct=true; Refresh();});
        filters[1].GetComponent<Button>().onClick.AddListener(()=>{correct=false; Refresh();});
        scroll.onValueChanged.AddListener(_=>HideTip());
        var data=Resources.Load<TextAsset>("Questions/ReviewNotes");
        if(data) foreach(var line in data.text.Split('\n'))
        {
            int split=line.IndexOf('\t');
            if(split>0)notes[line.Substring(0,split)]=line.Substring(split+1).Trim();
        }
    }

    public void Open()
    {
        main.SetActive(false);
        gameObject.SetActive(true);
        area=0; correct=true;
        Refresh();
    }

    void Close()
    {
        HideTip();
        gameObject.SetActive(false);
        main.SetActive(true);
    }

    void Refresh()
    {
        HideTip();
        foreach(var old in activeRows){old.gameObject.SetActive(false);Destroy(old.gameObject);}
        activeRows.Clear();
        for(int i=0;i<tabs.Length;i++) tabs[i].color=i==area?selectedTab:tabColors[i];
        filters[0].color=correct?correctColor:filterColors[0];
        filters[1].color=!correct?incorrectColor:filterColors[1];
        string bank=BattleQuestionBank.CanonicalKnowledge(progress.IslandNames[area]);
        if(!banks.TryGetValue(bank,out var questions))
            banks[bank]=questions=BattleQuestionBank.Parse(new[]{Resources.Load<TextAsset>("Questions/XML/"+bank)});
        var content=scroll.content;
        float stride=((RectTransform)template.transform).rect.height+rowGap;
        float extra=0;
        for(int i=0;i<levels.Length;i++)
        {
            var rows=questions.Where(q=>q.Difficulty==i+1 && progress.AttemptCount(q.Id,correct)>0).ToList();
            var header=levels[i];
            header.anchoredPosition=origins[i]-Vector2.up*extra;
            counts[i].text=rows.Count==0?"No questions yet":rows.Count+" question"+(rows.Count==1?"":"s");
            int index=0;
            foreach(var q in rows)
            {
                var hover=Instantiate(template,content,false);
                var row=(RectTransform)hover.transform;
                row.name=q.Id;
                row.anchoredPosition=header.anchoredPosition+rowOffset-Vector2.up*(index++*stride);
                hover.prompt.text=q.Prompt;
                int count=progress.AttemptCount(q.Id,correct);
                hover.attempts.text=count>1?"x"+count+"   ?":"?";
                hover.enter=()=>ShowTip(q,row);
                hover.exit=HideTip;
                activeRows.Add(hover);
                hover.gameObject.SetActive(true);
            }
            // The authored layout already includes one preview row below level one.
            extra+=rows.Count*stride-(i==0?90f:0f);
        }
        float bottom=-levels.Last().anchoredPosition.y+levels.Last().rect.height/2;
        if(activeRows.Count>0)
        {
            var last=(RectTransform)activeRows.Last().transform;
            bottom=Mathf.Max(bottom,-last.anchoredPosition.y+last.rect.height/2);
        }
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,bottom+20);
        scroll.StopMovement();
        content.anchoredPosition=Vector2.zero;
    }

    void ShowTip(Q q,RectTransform row)
    {
        answer.text="Answer: "+q.Answer();
        reason.text=notes.TryGetValue(q.Id,out var note)?note:"";
        Vector3 point=page.InverseTransformPoint(row.position);
        // Keep the preview below the tabs and off the hovered question.
        float gap = row.rect.height * 0.5f + tip.rect.height * 0.5f + 8f;
        float top = page.InverseTransformPoint(scroll.viewport.TransformPoint(
            new Vector2(0, scroll.viewport.rect.yMax))).y;
        float y = point.y + gap + tip.rect.height * 0.5f <= top ? point.y + gap : point.y - gap;
        tip.anchoredPosition = new Vector2(tipOffset.x, Mathf.Max(y, page.rect.yMin + tip.rect.height * 0.5f + 8f));
        tip.gameObject.SetActive(true);
    }
    void HideTip()=>tip.gameObject.SetActive(false);
}
