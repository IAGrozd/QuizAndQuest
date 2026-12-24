using UnityEngine;

public sealed class NumberOrrery : MonoBehaviour
{
    public BattleStageManager battle;
    public StageEnemySpawner spawner;
    public Transform view;
    public Light sun, beacon;
    public Renderer core;
    public Transform[] rings, digits;
    public float rotationSpeed=17, radius=5, twilightStart=40, twilightEnd=190;
    public Color night = new Color(.42f,.52f,.95f);
    public Color blue = new Color(.06f,.53f,1), purple = new Color(.69f,.09f,1), red = new Color(1,.03f,.05f);
    public Color gold = new Color(1,.64f,.08f);
    BattleCombatStats lord;
    Quaternion[] rest;
    Color day, fog;
    float intensity, angle, cooldown, alignment;
    bool finale, won;
    MaterialPropertyBlock block;

    void Awake()
    {
        rest = System.Array.ConvertAll(rings,r=>r.localRotation);
        day=sun.color;
        intensity=sun.intensity;
        fog=RenderSettings.fogColor;
        block=new MaterialPropertyBlock();
    }
    void OnEnable()
    {
        battle.OnBattleStarted+=Begin;
        battle.OnBattleEnded+=End;
    }
    void OnDisable()
    {
        battle.OnBattleStarted-=Begin;
        battle.OnBattleEnded-=End;
    }
    void Begin(int stage) { finale=stage==5; }
    void End(int stage) { if(stage==5) won=true; }

    void LateUpdate()
    {
        float dusk=Mathf.SmoothStep(0,1,Mathf.InverseLerp(twilightStart,twilightEnd,view.position.x));
        sun.color=Color.Lerp(day,night,dusk);
        sun.intensity=intensity*(1-.5f*dusk);
        RenderSettings.fogColor=Color.Lerp(fog,new Color(.18f,.18f,.42f),dusk);
        if(finale && !won && !lord && Time.time>=cooldown)
        {
            cooldown=Time.time+.2f;
            foreach(var enemy in spawner.GetAliveEnemies())
                if(enemy && enemy.TryGetComponent(out BattleCombatStats stats) && stats.DefinitionId=="Boss_NumberLord")
                    lord=stats;
        }
        float hp=lord ? lord.HpPercent : 100;
        bool critical=hp<25 && !won;
        if(won) alignment=Mathf.MoveTowards(alignment,1,Time.unscaledDeltaTime*.72f);
        else angle+=Time.deltaTime*rotationSpeed*(critical?3:hp<50?2:1);
        for(int i=0;i<rings.Length;i++)
        {
            var spin=rest[i]*Quaternion.AngleAxis(angle*(i==1?-1.35f:i+1), i==1?Vector3.right:Vector3.up);
            rings[i].localRotation=Quaternion.Slerp(spin,rest[0],alignment);
        }
        core.transform.localRotation=Quaternion.Euler(angle,0,angle*.72f);
        for(int j=0;j<digits.Length;j++)
        {
            float a=angle*Mathf.Deg2Rad+j*2*Mathf.PI/digits.Length;
            float r=radius+(critical?.7f*Mathf.Sin(3*Time.time+j*7):0);
            digits[j].position=core.transform.position+new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r*.77f,-1.7f);
        }
        Color tone=won?gold:critical?red:hp<50?purple:blue;
        float pulse=won?1+2*Mathf.Sin(alignment*Mathf.PI):critical?1+.7f*Mathf.Sin(10*Time.time):1;
        beacon.color=tone;
        beacon.intensity=6*pulse;
        block.SetColor("_BaseColor",tone);
        block.SetColor("_EmissionColor",tone*pulse);
        core.SetPropertyBlock(block);
    }
}
