using UnityEngine;

// Drives all seating sections with one scaled clock. The mesh animates on the GPU.
public sealed class ArenaCrowd : MonoBehaviour
{
    [SerializeField] BattleStageManager battle;
    [SerializeField, Range(0, 2)] float speed = 1;
    [SerializeField, Range(0, 1)] float idleCheering = .32f;
    [SerializeField, Range(0, 1)] float celebration = .95f;
    [SerializeField, Range(0, .35f)] float bounce = .14f;

    static readonly int Motion = Shader.PropertyToID("_CrowdMotion");
    MaterialPropertyBlock block;
    MeshRenderer[] sections;
    float clock, burstStart = -10, strength;

    void OnEnable()
    {
        var all = GetComponentsInChildren<MeshRenderer>(true);
        sections = System.Array.FindAll(all, r => r.sharedMaterial && r.sharedMaterial.HasProperty(Motion));
        if (!battle) battle = FindAnyObjectByType<BattleStageManager>();
        if (!battle) return;
        battle.OnBattleStarted += Welcome;
        battle.OnBattleEnded += Celebrate;
        battle.OnLevelCompleted += Celebrate;
    }

    void OnDisable()
    {
        if (battle)
        {
            battle.OnBattleStarted -= Welcome;
            battle.OnBattleEnded -= Celebrate;
            battle.OnLevelCompleted -= Celebrate;
        }
        foreach (var section in sections)
            if (section) section.SetPropertyBlock(null);
    }

    void Welcome(int stage) { burstStart = clock; strength = .65f; }
    void Celebrate(int stage) { burstStart = clock; strength = 1; }

    void LateUpdate()
    {
        block ??= new MaterialPropertyBlock();
        clock += Time.deltaTime * speed;
        float age = clock - burstStart;
        float cheer = Mathf.SmoothStep(0, 1, age / .32f) *
                      (1 - Mathf.SmoothStep(0, 1, (age - 1.65f) / 1.6f));
        block.SetVector(Motion, new Vector4(clock, idleCheering, cheer * strength * celebration, bounce));
        foreach (var section in sections)
            if (section && section.isVisible) section.SetPropertyBlock(block);
    }
}
