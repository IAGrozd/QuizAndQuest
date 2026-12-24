using System.Collections;
using System.IO;
using UnityEngine;

public sealed class CursedCaptainSpells : SampledBossSpells
{
    enum Clip { Arrival=1, Idle, Prepare, Thrust, Broadside, Anchor, Breaker, Hit, Counter, Curse, Storm, Finisher, Defeat }
    Clip clip;
    BattleCombatStats stats;
    BattleUnit victim;
    Transform aim;
    static readonly Vector3 PreviewTarget=new(0,.64f,1.34f);
    int cutlass, anchorIndex;
    bool casting, ascended, landed;
    Vector3 impactPoint;
    float elapsed;
    int Frame => Mathf.Min(1+(int)(elapsed*30),clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length/30f;
    Clip Rest => ascended ? Clip.Storm : Clip.Idle;

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<CursedCaptainSpells>()) return;
        var source=unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource=Resources.Load<TextAsset>("CursedCaptain");
        if (!source || !resource) { Debug.LogError("Missing Mad Painter model or motion data",unit); return; }
        var spells=unit.gameObject.AddComponent<CursedCaptainSpells>();
        using var br=new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br,source,"Boss_CursedCaptain");
        spells.cutlass=System.Array.IndexOf(spells.labels,"Cutlass");
        spells.anchorIndex=System.Array.IndexOf(spells.labels,"Anchor");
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
            if (stats && stats.HpPercent < 25) { ascended=true; Play(Clip.Curse); }
        }
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target,int attacks,bool defended,bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Curse)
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
        var spell=GetComponent<BossCombat>().Special(target.GetComponent<BattleCombatStats>())
            ? Clip.Finisher : (attacks%4) switch {
                0=>Clip.Thrust, 1=>Clip.Broadside, 2=>Clip.Anchor, _=>Clip.Breaker };
        if (counter) spell=Clip.Counter;
        Play(spell);
        int impact=spell switch {
            Clip.Thrust=>32, Clip.Broadside=>26, Clip.Anchor=>51, Clip.Breaker=>41,
            Clip.Counter=>22, _=>53
        };
        while (this && isActiveAndEnabled && casting && Frame<impact) yield return null;
        if (!this || !casting || !victim || !victim.IsAlive) yield break;
        // Leave spray at the impact point even if the hero falls.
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
            Clip.Thrust=>(frame-15)/17f, Clip.Broadside=>(frame-18)/8f,
            Clip.Anchor=>(frame-32)/19f, Clip.Breaker=>(frame-32)/9f,
            Clip.Counter=>(frame-12)/10f, Clip.Finisher=>(frame-36)/17f,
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
                if (id=="Cutlass" && hand)
                {
                    p.position=transform.InverseTransformPoint(hand.position);
                    p.rotation=Quaternion.Euler(32,0,-15);
                }
                else p.scale=Vector3.zero;
            }
            else if (id=="Dial" || id=="Needle")
            {
                if (ascended && clip!=Clip.Curse && clip!=Clip.Defeat)
                    p=clips[(int)Clip.Storm][(int)(Time.time*30)%clips[(int)Clip.Storm].Length][i];
            }
            else if (casting && id!="Cutlass" && p.scale.sqrMagnitude>.000001f)
            {
                // At melee range the full blade can extend past the chest.
                // Launch from the guard and preserve the authored arc.
                if (id=="Mark")
                {
                    p.position=goal+screen*new Vector3(0,.41f,-.12f);
                    p.rotation=screen;
                    p.scale*=.64f;
                }
                else if (id.StartsWith("Link"))
                {
                    var blade=poses[cutlass];
                    var guard=blade.position+blade.rotation*Vector3.up*.067f;
                    var anchor=poses[anchorIndex].position+(goal-PreviewTarget)*u;
                    var launch=clips[(int)Clip.Anchor][31][cutlass];
                    anchor-=launch.rotation*Vector3.up*(.356f*(1-u));
                    var chain=anchor-guard;
                    p.position=guard+chain*((id[4]-'0'+1)/11f);
                    if (chain.sqrMagnitude>.00001f)
                        p.rotation=Quaternion.FromToRotation(Vector3.right,chain)*Quaternion.Euler((id[4]%2)*90,0,0);
                    p.scale.x=chain.magnitude/11f/.049f;
                }
                else
                {
                    p.position+=(goal-PreviewTarget)*u;
                    if (u<1 && (id=="Anchor" || id.StartsWith("Wave")))
                    {
                        int start=clip switch { Clip.Thrust=>15, Clip.Broadside=>18,
                            Clip.Counter=>12, Clip.Finisher=>36, _=>32 };
                        var launch=clips[(int)clip][start-1][cutlass];
                        p.position-=launch.rotation*Vector3.up*(.356f*(1-u));
                    }
                }
                if(id=="Splash" || id.StartsWith("Foam"))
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
