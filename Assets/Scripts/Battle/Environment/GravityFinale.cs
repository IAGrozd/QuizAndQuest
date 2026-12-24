using UnityEngine;

public sealed class GravityFinale : MonoBehaviour
{
    public BattleStageManager battle;
    public StageEnemySpawner spawner;
    public Transform view, hole;
    public Transform[] rings, debris;
    public Light sun, pulse;
    public float orbitSpeed=12, collapseSeconds=2;
    [Range(0,2)] public float burstIntensity = 1;
    [Min(.1f)] public float waveSeconds = 1;
    public Color night = new Color(.09f,.11f,.27f);
    public Color critical = new Color(1,.17f,.08f);
    public LineRenderer[] discharges;
    Material original, sky;
    Color day, calm;
    Vector3 startScale;
    BattleCombatStats boss;
    float nextScan, brightness, progress, elapsed;
    bool won;

    void Awake()
    {
        original=RenderSettings.skybox;
        sky=new Material(original);
        RenderSettings.skybox=sky;
        day=RenderSettings.fogColor;
        calm=pulse.color;
        brightness=sun.intensity;
        startScale=hole.localScale;
    }
    void OnEnable() => battle.OnBattleEnded+=End;
    void OnDisable() => battle.OnBattleEnded-=End;
    void OnDestroy()
    {
        if(RenderSettings.skybox==sky) RenderSettings.skybox=original;
        if(sky) Destroy(sky);
    }
    void End(int stage) { if(stage==5) won=true; }

    void LateUpdate()
    {
        if(!won && !boss && battle.CurrentStage==4 && Time.time>=nextScan) {
            nextScan=Time.time+.25f;
            foreach(var enemy in spawner.GetAliveEnemies())
                if(enemy && enemy.TryGetComponent(out BattleCombatStats stats) && stats.DefinitionId=="Boss_GravityLord")
                    boss=stats;
        }
        float hp=boss ? boss.HpPercent : 100;
        float stress=hp<25 ? 1 : hp<50 ? .65f : hp<75 ? .33f : 0;
        if(won) elapsed+=Time.unscaledDeltaTime;
        float duration=Mathf.Max(.1f,collapseSeconds);
        progress=Mathf.Clamp01(elapsed/duration);
        float wave=Mathf.Clamp01((elapsed-duration*.8f)/Mathf.Max(.1f,waveSeconds));
        float flash=Mathf.Exp(-Mathf.Pow((elapsed-duration*.91f)/.17f,2))*burstIntensity;
        float clear=Mathf.SmoothStep(0,1,wave);
        float shrink=Mathf.SmoothStep(0,1,progress);
        float dusk=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-155,93,view.position.x))*(1-clear);
        RenderSettings.fogColor=Color.Lerp(day,night,dusk);
        sun.intensity=brightness*(1-.33f*dusk);
        float step=Time.deltaTime*orbitSpeed*(1+stress*2+shrink*3)*(1-clear);
        for(int i=0;i<rings.Length;i++) if(rings[i]) rings[i].Rotate(Vector3.forward,step*(4-i),Space.Self);
        foreach(var rock in debris) if(rock) rock.RotateAround(hole.position,Vector3.forward,step);
        foreach(var bolt in discharges) if(bolt) bolt.enabled=!won && hp<50 && Mathf.Sin(Time.time*11)>0;
        float flicker=Mathf.Sin(Time.time*10)*stress;
        pulse.color=Color.Lerp(Color.Lerp(calm,critical,stress),Color.white,flash);
        pulse.intensity=(9+5*flicker)*(1-shrink)+44*flash;
        hole.localScale=startScale*((1-shrink)*(1+.046f*flicker));
        Vector3 p=hole.position;
        sky.SetVector("_Lens",new Vector4(p.x,p.y,p.z,(1+stress)*(1-shrink)));
        sky.SetVector("_Burst",new Vector4(wave,flash,burstIntensity,0));
        sky.SetFloat("_Clear",clear);
    }
}
