using UnityEngine;

// The turn coroutine advances all missiles together and owns damage resolution.
public sealed class BattleFireball : MonoBehaviour
{
    [System.Serializable]
    public sealed class Settings
    {
        [ColorUsage(false)] public Color mainColor = new Color(1f, 0.29f, 0.025f);
        [ColorUsage(false)] public Color enemyColor = new Color(0.39f, 0.22f, 1f);
        [Min(1f)] public float speed = 19f;
        [Min(0.05f)] public float radius = 0.43f;
        [Min(0f)] public float releaseDelay = 0.45f;
    }

    public BattleUnit Target { get; private set; }
    private Transform aim;
    private ParticleSystem particles;
    private Material material;
    private Color flame, core, ember;
    private float radius, speed;
    private System.Random noise;

    internal static Transform Bone(BattleUnit unit, HumanBodyBones bone)
    {
        var rig = unit.Animation?.CurrentAnimator;
        return rig != null && rig.isHuman && rig.isInitialized ? rig.GetBoneTransform(bone) : null;
    }

    private Vector3 Destination => aim != null ? aim.position : Target.transform.position + Vector3.up * 2.5f;
    public float SecondsToImpact => Vector3.Distance(transform.position, Destination) / speed;

    public static BattleFireball Launch(BattleUnit caster, BattleUnit target, Settings settings)
    {
        var go = new GameObject("Fireball → " + target.name);
        var ball = go.AddComponent<BattleFireball>();
        ball.Target = target;
        ball.aim = Bone(target, HumanBodyBones.Chest) ?? Bone(target, HumanBodyBones.Spine);
        var left = Bone(caster, HumanBodyBones.LeftHand);
        var right = Bone(caster, HumanBodyBones.RightHand);
        var hand = right != null ? right : left;
        if (left != null && right != null &&
            Vector3.Dot(left.position - right.position, caster.transform.forward) > 0f)
            hand = left;
        go.transform.position = hand != null ? hand.position :
            caster.transform.position + Vector3.up * 2.6f + caster.transform.forward * 0.6f;
        ball.speed = Mathf.Max(1f, settings.speed);
        ball.radius = Mathf.Max(0.05f, settings.radius);
        ball.InitializeEffect(caster.TryGetComponent<BossCombat>(out var boss) ? boss.spellColor :
            caster.Team == BattleUnit.Side.Hero ? settings.mainColor : settings.enemyColor);
        ball.EmitCore();
        return ball;
    }

    private void InitializeEffect(Color tint)
    {
        // Visual noise must not change the battle RNG (dodges, counters, turn order).
        noise = new System.Random();
        flame = tint;
        Color.RGBToHSV(tint, out float hue, out float saturation, out float value);
        float shift = hue < 0.5f ? 0.095f : -0.095f;
        core = Color.HSVToRGB(Mathf.Repeat(hue + shift, 1f), saturation * 0.78f, value);
        ember = Color.HSVToRGB(Mathf.Repeat(hue - shift * 0.5f, 1f), saturation, value);
        particles = gameObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = 512;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
        material = new Material(Resources.Load<Shader>("FireballGlow"));
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortMode = ParticleSystemSortMode.OldestInFront;
        particles.Play();
    }

    private float Random01() => (float)noise.NextDouble();
    private Vector3 Scatter() => new Vector3(Random01() - 0.5f, Random01() - 0.5f, Random01() - 0.5f);

    private void Emit(Vector3 position, Vector3 velocity, Color tint, float diameter, float life)
    {
        particles.Emit(new ParticleSystem.EmitParams {
            position = position, velocity = velocity, startColor = tint,
            startSize = diameter * radius, startLifetime = life
        }, 1);
    }

    private void EmitCore()
    {
        var p = transform.position;
        Emit(p, Vector3.zero, new Color(flame.r, flame.g, flame.b, 0.24f), 5f, 0.075f);
        Emit(p, Vector3.zero, flame, 2.7f, 0.085f);
        Emit(p, Vector3.zero, core, 1.75f, 0.08f);
    }

    public bool Advance(float deltaTime)
    {
        if (deltaTime <= 0f) return false;
        Vector3 start = transform.position;
        Vector3 end = Destination;
        Vector3 next = Vector3.MoveTowards(start, end, speed * deltaTime);
        transform.position = next;
        int samples = Mathf.Clamp(Mathf.CeilToInt((next - start).magnitude / radius * 2f), 1, 24);
        for (int i = 0; i < samples; i++)
        {
            var p = Vector3.Lerp(start, next, i / (float)samples);
            Emit(p + Scatter() * radius, Vector3.up * 1.5f + Scatter(), ember, 1.55f, 0.18f);
            Emit(p, Scatter() * 2f, flame, 1.2f, 0.11f);
            if (Random01() < 0.55f) Emit(p, Scatter() * 5f, core, 0.34f, 0.32f);
        }
        EmitCore();
        if (next != end) return false;
        Emit(next, Vector3.zero, core, 4.5f, 0.18f);
        for (int i = 0; i < 38; i++)
            Emit(next, Scatter().normalized * (2f + Random01() * 6f),
                i % 2 == 0 ? flame : core, 0.25f + Random01() * 0.8f, 0.16f + Random01() * 0.24f);
        Destroy(gameObject, 0.45f);
        return true;
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
