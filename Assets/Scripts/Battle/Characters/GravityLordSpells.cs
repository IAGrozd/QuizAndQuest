using System.Collections;
using System.IO;
using UnityEngine;

public sealed class GravityLordSpells : SampledBossSpells
{
    enum Clip { Arrival=1, Idle, Prepare, Pulse, Wave, Binary, Inversion, Hit, Counter, Collapse, Horizon, Singularity, Defeat }
    Clip clip;
    BattleCombatStats stats;
    BattleUnit victim;
    Transform aim;
    static readonly Vector3 PreviewTarget=new(0,.64f,1.34f);
    Transform shock;
    int core;
    bool casting, ascended, landed;
    Vector3 impactPoint;
    float elapsed;
    int Frame => Mathf.Min(1+(int)(elapsed*30),clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length/30f;
    Clip Rest => ascended ? Clip.Horizon : Clip.Idle;

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<GravityLordSpells>()) return;
        var source=unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource=Resources.Load<TextAsset>("GravityLord");
        if (!source || !resource) { Debug.LogError("Missing Gravity Lord model or motion data",unit); return; }
        var spells=unit.gameObject.AddComponent<GravityLordSpells>();
        using var br=new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br,source,"Boss_GravityLord");
        spells.core=System.Array.IndexOf(spells.labels,"Core");
        spells.shock=spells.transform.Find("Splash");
        spells.Play(Clip.Arrival);
    }

    void Play(Clip next)
    {
        clip=next;
        elapsed=0;
        Sample();
    }

    public override void React(BattleCharacterAnimator.Motion motion)
    {
        bool moving=motion==BattleCharacterAnimator.Motion.Walking;
        if (moving!=walking)
        {
            SetWalking(moving);
        }
        if (motion is BattleCharacterAnimator.Motion.Death or BattleCharacterAnimator.Motion.Hit)
        {
            casting=false;
            victim=null;
            if (clip!=Clip.Defeat)
                Play(motion==BattleCharacterAnimator.Motion.Death ? Clip.Defeat : Clip.Hit);
        }
        else if (motion==BattleCharacterAnimator.Motion.Idle && clip==Clip.Defeat) Play(Clip.Arrival);
    }

    void LateUpdate()
    {
        // Resume the phase change once the return run has finished.
        if (walking && clip==Clip.Collapse) { Sample(); return; }
        elapsed+=Time.deltaTime;
        if (clip==Clip.Defeat) { Sample(); return; }
        if (casting && ((!landed && (!victim || !victim.IsAlive)) || elapsed>Duration+1))
        {
            casting=false;
            victim=null;
            Play(Rest);
        }
        if (!casting && elapsed>=Duration) Play(Rest);
        if (!casting && !ascended && !walking && clip==Clip.Idle)
        {
            if (!stats) stats=GetComponent<BattleCombatStats>();
            if (stats && stats.HpPercent < 66) { ascended=true; Play(Clip.Collapse); }
        }
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target,int attacks,bool defended,bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Collapse)
        {
            if (!this || !isActiveAndEnabled || !target || !target.IsAlive) yield break;
            yield return null;
        }
        if (!target || !target.IsAlive || clip==Clip.Defeat) yield break;
        landed=false;
        victim=target;
        aim=BattleFireball.Bone(target,HumanBodyBones.Chest) ?? BattleFireball.Bone(target,HumanBodyBones.Spine);
        casting=true;
        if (!counter)
        {
            Play(Clip.Prepare);
            while (this && isActiveAndEnabled && casting && elapsed<Duration) yield return null;
        }
        if (!this || !isActiveAndEnabled || !casting) yield break;
        // Strike increments Attacks after the cast. Every second hit emits a wave.
        var pattern = GetComponent<BossCombat>().Pattern;
        var spell = pattern.UntilSpecial == 1
            ? (pattern.Phase == 3 ? Clip.Singularity : Clip.Wave)
            : (attacks%3) switch { 0=>Clip.Pulse, 1=>Clip.Binary, _=>Clip.Inversion };
        if (counter) spell=Clip.Counter;
        Play(spell);
        int impact=spell switch {
            Clip.Pulse=>32, Clip.Wave=>26, Clip.Binary=>51, Clip.Inversion=>41,
            Clip.Counter=>22, _=>53
        };
        while (this && isActiveAndEnabled && casting && Frame<impact) yield return null;
        if (!this || !casting || !victim || !victim.IsAlive) yield break;
        // Leave the field at the impact point even if the hero falls.
        impactPoint=aim ? aim.position : victim.transform.position+Vector3.up*2.5f;
        landed=true;
        GameSounds.Play(counter ? GameSounds.Bank?.Counter : GameSounds.Bank?.Attack);
    }

    public override IEnumerator Recover()
    {
        while (this && isActiveAndEnabled && casting && elapsed<Duration) yield return null;
        casting=false;
        victim=null;
    }


    // Called only for secondaries selected by the group attack.
    public void Ripple(BattleUnit hero)
    {
        if (isActiveAndEnabled && shock && hero)
            StartCoroutine(Spread(hero));
    }

    IEnumerator Spread(BattleUnit hero)
    {
        var chest=BattleFireball.Bone(hero,HumanBodyBones.Chest) ?? BattleFireball.Bone(hero,HumanBodyBones.Spine);
        var ripple=Instantiate(shock,transform,false);
        ripple.name="Ripple_"+hero.name;
        ripple.gameObject.SetActive(true);
        var end=chest ? chest.position : hero.transform.position+Vector3.up*2.5f;
        for(float t=0;t<.52f;t+=Time.deltaTime)
        {
            if (chest && hero && hero.IsAlive) end=chest.position;
            ripple.position=Vector3.Lerp(impactPoint,end,Mathf.Clamp01(t/.16f));
            var camera=Camera.main;
            if (camera) ripple.rotation=camera.transform.rotation*Quaternion.Euler(90,0,0);
            ripple.localScale=Vector3.one*(t<.16f ? .3f+4*t : (1f+2*t)*Mathf.Clamp01((.52f-t)/.18f));
            yield return null;
        }
        Destroy(ripple.gameObject);
    }

    float Travel(int frame)
    {
        return clip switch {
            Clip.Pulse=>(frame-15)/17f, Clip.Wave=>(frame-18)/8f,
            Clip.Binary=>(frame-32)/19f, Clip.Inversion=>(frame-32)/9f,
            Clip.Counter=>(frame-12)/10f, Clip.Singularity=>(frame-36)/17f,
            _=>0f
        };
    }


    void Sample()
    {
        if (UseAnimatorPose(clip==Clip.Defeat)) return;
        var world=landed && casting ? impactPoint : victim ? (aim ? aim.position :
            victim.transform.position+Vector3.up*2.5f) : transform.TransformPoint(PreviewTarget);
        var goal=transform.InverseTransformPoint(world);
        var poses=MotionFrame((int)clip,Frame);
        float u=Mathf.Clamp01(Travel(Frame));
        var camera=Camera.main;
        var screen=camera ? Quaternion.Inverse(transform.rotation)*camera.transform.rotation : Quaternion.identity;
        for (int i=0;i<nodes.Length;i++)
        {
            var t=nodes[i];
            var p=poses[i];
            if (i<boneCount) { p.Apply(t); continue; }
            var id=labels[i];
            if (walking && clips[0]==null)
            {
                if (id=="Staff" && hand)
                {
                    p.position=transform.InverseTransformPoint(hand.position);
                    p.rotation=Quaternion.Euler(32,0,-15);
                }
                else p.scale=Vector3.zero;
            }
            else if (id=="Well" || id.StartsWith("Rock"))
            {
                if (ascended && clip!=Clip.Collapse && clip!=Clip.Defeat)
                    p=clips[(int)Clip.Horizon][(int)(Time.time*30)%clips[(int)Clip.Horizon].Length][i];
            }
            else if (casting && id!="Staff" && p.scale.sqrMagnitude>.000001f)
            {
                p.position+=(goal-PreviewTarget)*u;
                // Keep the low arc above the arena without moving either endpoint.
                if (clip==Clip.Inversion && u>0 && u<1)
                {
                    p.position+=Vector3.up*(.24f*Mathf.Sin(Mathf.PI*u));
                    if (id.StartsWith("Front")) p.scale*=.8f;
                }
                if (id.StartsWith("Wake"))
                {
                    int launch=clip==Clip.Pulse ? 15 : clip==Clip.Binary ? 32 : 12;
                    var origin=clips[(int)clip][launch-1][core].position;
                    var back=origin-p.position;
                    if (back.sqrMagnitude>.000001f)
                        p.rotation=Quaternion.FromToRotation(Vector3.back,back.normalized);
                    p.scale.z*=Mathf.Clamp01(back.magnitude/.48f);
                }
                if(id=="Splash" || id.StartsWith("Dust"))
                {
                    var center=id=="Splash" ? FlashPosition(goal) : goal;
                    p.position=center+screen*(p.position-goal);
                    p.rotation=screen*p.rotation;
                }
            }
            bool active=p.scale.sqrMagnitude>.000001f;
            if (t.gameObject.activeSelf!=active) t.gameObject.SetActive(active);
            if (active) p.Apply(t);
        }
    }
}
