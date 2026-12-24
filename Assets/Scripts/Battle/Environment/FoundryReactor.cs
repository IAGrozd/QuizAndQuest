using UnityEngine;

public sealed class FoundryReactor : MonoBehaviour
{
    public BattleStageManager battle;
    public StageEnemySpawner spawner;
    public Transform view;
    public Light sun, beacon;
    public Renderer heart;
    public Transform[] rings, electrons;
    public Vector2 transition = new Vector2(-60,195);
    public Color haze = new Color(.39f,.65f,.42f);
    public Color unstable = new Color(1,.18f,.035f);
    public float rotationSpeed = 24;
    public float orbitSpeed = 1.6f;
    public Vector2 orbitRadius = new Vector2(3,2);
    public float shutdownSeconds = 1.3f;
    BattleCombatStats boss;
    Color fog, normal;
    float brightness, power = 1, nextScan, orbit;
    bool complete;
    MaterialPropertyBlock block;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        fog = RenderSettings.fogColor;
        brightness = sun.intensity;
        normal = beacon.color;
    }

    void OnEnable() => battle.OnBattleEnded += Finish;
    void OnDisable() => battle.OnBattleEnded -= Finish;
    void Finish(int stage) { if (stage == 5) complete = true; }

    void LateUpdate()
    {
        float dusk = Mathf.SmoothStep(0,1,Mathf.InverseLerp(transition.x,transition.y,view.position.x));
        RenderSettings.fogColor = Color.Lerp(fog,haze,dusk);
        sun.intensity = brightness * (1 - .38f*dusk);
        if (!complete && !boss && battle.CurrentStage == 4 && Time.time >= nextScan)
        {
            nextScan = Time.time + .25f;
            foreach (var enemy in spawner.GetAliveEnemies())
                if (enemy && enemy.TryGetComponent(out BattleCombatStats stats) && stats.DefinitionId == "Boss_MadAlchemist")
                    boss = stats;
        }
        float stress = boss ? 1 - Mathf.Clamp01(boss.HpPercent / 100) : 0;
        if (complete) power = Mathf.MoveTowards(power,0,Time.unscaledDeltaTime / Mathf.Max(.01f,shutdownSeconds));
        float step = power * (1 + 2*stress) * Time.deltaTime;
        for (int i=0;i<rings.Length;i++)
            if (rings[i]) rings[i].Rotate(Vector3.up,step*rotationSpeed*(i==1?-1.4f:1),Space.World);
        orbit += step*orbitSpeed;
        for (int i=0;i<electrons.Length;i++)
        {
            float a = i*Mathf.PI/3, p = orbit+i*2.1f;
            // FBX child transforms use centimetres and a mirrored X axis.
            if (electrons[i]) electrons[i].localPosition = .01f * (orbitRadius.x*Mathf.Cos(p)*new Vector3(-Mathf.Cos(a),0,Mathf.Sin(a))
                + Vector3.up*(orbitRadius.y*Mathf.Sin(p)));
        }
        float glow = power*(1+.28f*Mathf.Sin(Time.time*(3+stress*10)));
        beacon.intensity = 8*glow;
        beacon.color = Color.Lerp(normal,unstable,stress);
        block.SetColor("_BaseColor",Color.Lerp(Color.black,beacon.color,glow));
        block.SetColor("_EmissionColor",beacon.color*glow);
        heart.SetPropertyBlock(block);
    }
}
