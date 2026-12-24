using UnityEngine;

public sealed class BiologyForest : MonoBehaviour
{
    [SerializeField] BattleStageManager battle;
    [SerializeField] StageEnemySpawner spawner;
    [SerializeField] Transform view;
    [SerializeField] Light sun, heartLight;
    [SerializeField] Renderer core, tree;
    [SerializeField] Color twilight = new Color(.46f,.58f,1);
    [SerializeField] Color mist = new Color(.17f,.22f,.39f);
    [SerializeField] Color healthy = new Color(.32f,.75f,.22f);
    [SerializeField] float startX = -45, endX = 155;
    [SerializeField] float beatSpeed = 4;
    BattleCombatStats king;
    MaterialPropertyBlock block;
    Vector3 scale;
    Color day, haze;
    float brightness, phase, recovery, retry;
    bool finale, won;

    void Awake()
    {
        scale = core.transform.localScale;
        block = new MaterialPropertyBlock();
        day = sun.color;
        brightness = sun.intensity;
        haze = RenderSettings.fogColor;
    }
    void OnEnable()
    {
        battle.OnBattleStarted += Begin;
        battle.OnBattleEnded += End;
    }
    void OnDisable()
    {
        battle.OnBattleStarted -= Begin;
        battle.OnBattleEnded -= End;
    }
    void Begin(int stage) { finale = stage == 5; }
    void End(int stage) { if (stage == 5) won = true; }

    void LateUpdate()
    {
        if (finale && !king && !won && Time.time >= retry)
        {
            retry = Time.time + .2f;
            foreach (var enemy in spawner.GetAliveEnemies())
                if (enemy && enemy.TryGetComponent(out BattleCombatStats stats) &&
                    stats.DefinitionId == "Boss_MutationKing") king = stats;
        }
        if (won) recovery = Mathf.MoveTowards(recovery,1,Time.unscaledDeltaTime*.75f);
        float dusk = Mathf.SmoothStep(0,1,Mathf.InverseLerp(startX,endX,view.position.x))*(1-recovery);
        sun.color = Color.Lerp(day,twilight,dusk);
        sun.intensity = brightness*(1-.55f*dusk);
        RenderSettings.fogColor = Color.Lerp(haze,mist,dusk);
        float hp = king ? king.HpPercent : 100;
        phase += Time.deltaTime*beatSpeed*(hp<50 ? 2 : 1);
        float pulse = .5f+.5f*Mathf.Sin(phase);
        Color tint = Color.Lerp(hp<25 ? new Color(1,.04f,.02f) : new Color(.36f,1,.13f),healthy,recovery);
        heartLight.color = tint;
        heartLight.intensity = (finale ? 6+5*pulse : 2+pulse)*(1-recovery);
        core.transform.localScale = scale*(1+.14f*pulse*(1-recovery));
        block.SetColor("_BaseColor",tint);
        block.SetColor("_EmissionColor",tint*(.6f+pulse)*(1-recovery));
        core.SetPropertyBlock(block);
        if (!won) return;
        var materials = tree.sharedMaterials;
        for (int i=0;i<materials.Length;i++)
        {
            var mat=materials[i];
            if (mat.name=="QQ_71391f" || mat.name=="QQ_ab6436" || mat.name=="QQ_187a85") continue;
            block.SetColor("_BaseColor",Color.Lerp(mat.color,healthy*(.8f+.1f*(i%4)),recovery));
            block.SetColor("_EmissionColor",mat.GetColor("_EmissionColor")*(1-recovery));
            tree.SetPropertyBlock(block,i);
        }
        if (recovery>=1) enabled=false;
    }
}
