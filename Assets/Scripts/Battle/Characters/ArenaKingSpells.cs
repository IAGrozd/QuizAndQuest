using System.Collections;
using System.IO;
using UnityEngine;

public sealed class ArenaKingSpells : SampledBossSpells
{
    enum Clip { Arrival=1, Idle, Prepare, Jab, Slam, Uppercut, Quake, Hit, Counter, Roar, Champion, CrownFall, Defeat }
    Clip clip;
    BattleCombatStats stats;
    BattleUnit victim;
    Transform aim;
    static readonly Vector3 PreviewTarget=new(0,.64f,1.34f);
    Vector3 groundPoint;
    bool casting, ascended, landed;
    Vector3 impactPoint;
    float elapsed;
    int Frame => Mathf.Min(1+(int)(elapsed*30),clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length/30f;
    Clip Rest => ascended ? Clip.Champion : Clip.Idle;

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<ArenaKingSpells>()) return;
        var source=unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource=Resources.Load<TextAsset>("ArenaKing");
        if (!source || !resource) { Debug.LogError("Missing Arena King model or motion data",unit); return; }
        var spells=unit.gameObject.AddComponent<ArenaKingSpells>();
        using var br=new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br,source,"Boss_ArenaKing");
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
        if (walking && (clip==Clip.Roar || clip==Clip.Arrival)) { Sample(); return; }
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
            if (stats && stats.HpPercent < 25) { ascended=true; Play(Clip.Roar); }
        }
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target,int attacks,bool defended,bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Roar)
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
        var spell=(attacks%6) switch {
            0=>Clip.Jab, 1=>Clip.Uppercut, 2=>Clip.Slam, 3=>Clip.Quake,
            4=>Clip.Jab, _=>Clip.CrownFall };
        if (counter) spell=Clip.Counter;
        Play(spell);
        int impact=spell switch {
            Clip.Jab=>32, Clip.Slam=>26, Clip.Uppercut=>51, Clip.Quake=>41,
            Clip.Counter=>22, _=>53
        };
        while (this && isActiveAndEnabled && casting && Frame<impact) yield return null;
        if (!this || !casting || !victim || !victim.IsAlive) yield break;
        groundPoint=victim.transform.position;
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


    float Travel(int frame)
    {
        return clip switch {
            Clip.Jab=>(frame-15)/17f, Clip.Slam=>(frame-18)/8f,
            Clip.Uppercut=>(frame-32)/19f, Clip.Quake=>(frame-32)/9f,
            Clip.Counter=>(frame-12)/10f, Clip.CrownFall=>(frame-36)/17f,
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
                if (id=="Hammer" && hand)
                {
                    p.position=transform.InverseTransformPoint(hand.position);
                    p.rotation=Quaternion.Euler(32,0,-15);
                }
                else p.scale=Vector3.zero;
            }
            else if (id=="Arena" || id=="Crown")
            {
                if (ascended && clip!=Clip.Roar && clip!=Clip.Defeat)
                    p=clips[(int)Clip.Champion][(int)(Time.time*30)%clips[(int)Clip.Champion].Length][i];
            }
            else if (casting && id!="Hammer" && id!="Guard" && p.scale.sqrMagnitude>.000001f)
            {
                if (id.StartsWith("Shock") || id.StartsWith("Crack") || id.StartsWith("Stone"))
                {
                    var ground=landed ? groundPoint : victim ? victim.transform.position : world;
                    float radius=clip==Clip.CrownFall ? 1.47f : clip==Clip.Quake ? 1.22f : 1f;
                    if (id.StartsWith("Stone"))
                    {
                        p.position=Vector3.forward*PreviewTarget.z+(p.position-Vector3.forward*PreviewTarget.z)*radius;
                    }
                    else p.scale*=radius;
                    p.position+=transform.InverseTransformPoint(ground)-Vector3.forward*PreviewTarget.z;
                }
                else
                {
                    p.position+=(goal-PreviewTarget)*u;
                    if (id.StartsWith("Arc"))
                    {
                        // Show the sweep in the screen plane even when the hammer is edge-on.
                        float angle=clip switch {
                            Clip.Jab=>-36, Clip.Uppercut=>62, Clip.Counter=>-45,
                            Clip.Quake=>-20, Clip.CrownFall=>28, _=>0 };
                        p.rotation=screen*Quaternion.Euler(0,0,angle)*Quaternion.Euler(0,-90,0);
                        p.scale*=clip==Clip.Jab || clip==Clip.Counter ? 1.45f : 1f;
                    }
                    if (id=="Splash") p.position+=FlashPosition(goal)-goal;
                    if (id.StartsWith("Spark"))
                    {
                        p.position=goal+screen*(p.position-goal);
                        p.rotation=screen*p.rotation;
                    }
                }
            }
            if (id=="Guard" || id=="Crown" || id=="Splash")
                p.rotation=screen*Quaternion.AngleAxis(73,Vector3.up)*p.rotation;
            bool active=p.scale.sqrMagnitude>.000001f;
            if (t.gameObject.activeSelf!=active) t.gameObject.SetActive(active);
            if (active) p.Apply(t);
        }
    }
}
