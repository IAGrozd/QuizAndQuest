using System.Collections;
using System.IO;
using UnityEngine;

public sealed class RiddleMasterSpells : SampledBossSpells
{
    enum Clip { Arrival=1, Idle, Prepare, Enigma, Labyrinth, Mirrors, KeyTurn, Hit, Counter, Unmask, Oracle, Paradox, Defeat }
    Clip clip;
    BattleCombatStats stats;
    BattleUnit victim;
    Transform aim;
    static readonly Vector3 PreviewTarget=new(0,.64f,1.34f);
    BossCombat boss;
    int lockIndex;
    bool weak;
    bool casting, ascended, landed;
    Vector3 impactPoint;
    float elapsed;
    int Frame => Mathf.Min(1+(int)(elapsed*30),clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length/30f;
    Clip Rest => ascended ? Clip.Oracle : Clip.Idle;

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<RiddleMasterSpells>()) return;
        var source=unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource=Resources.Load<TextAsset>("RiddleMaster");
        if (!source || !resource) { Debug.LogError("Missing Riddle Master model or motion data",unit); return; }
        var spells=unit.gameObject.AddComponent<RiddleMasterSpells>();
        using var br=new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br,source,"Boss_RiddleMaster");
        spells.lockIndex=System.Array.IndexOf(spells.labels,"Lock");
        spells.boss=unit.GetComponent<BossCombat>();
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
        if (walking && clip==Clip.Unmask) { Sample(); return; }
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
            if (stats && stats.HpPercent < 25) { ascended=true; Play(Clip.Unmask); }
        }
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target,int attacks,bool defended,bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Unmask)
        {
            if (!this || !isActiveAndEnabled || !target || !target.IsAlive) yield break;
            yield return null;
        }
        if (!target || !target.IsAlive || clip==Clip.Defeat) yield break;
        weak=!counter && boss.Special(target.GetComponent<BattleCombatStats>());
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
        var spell=(attacks%5) switch {
            0=>Clip.Enigma, 1=>Clip.Labyrinth, 2=>Clip.Mirrors,
            3=>Clip.KeyTurn, _=>Clip.Paradox };
        if (counter) spell=Clip.Counter;
        Play(spell);
        int impact=spell switch {
            Clip.Enigma=>32, Clip.Labyrinth=>26, Clip.Mirrors=>51, Clip.KeyTurn=>41,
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


    float Travel(int frame)
    {
        return clip switch {
            Clip.Enigma=>(frame-15)/17f, Clip.Labyrinth=>(frame-18)/8f,
            Clip.Mirrors=>(frame-32)/19f, Clip.KeyTurn=>(frame-32)/9f,
            Clip.Counter=>(frame-12)/10f, Clip.Paradox=>(frame-36)/17f,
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
        bool open=casting ? weak : boss && boss.Special(null);
        var glyphRotation=screen*Quaternion.AngleAxis(255,Vector3.up);
        var lockOffset=screen*new Vector3(-.09f,-.04f,-.03f);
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
            else if (id=="Well" || id.StartsWith("Tile"))
            {
                if (ascended && clip!=Clip.Unmask && clip!=Clip.Defeat)
                    p=clips[(int)Clip.Oracle][(int)(Time.time*30)%clips[(int)Clip.Oracle].Length][i];
            }
            else if (id=="Lock" || id=="Latch")
            {
                p.position+=lockOffset;
                if (open && id=="Latch")
                {
                    var hinge=new Vector3(-.056f,.01f,0);
                    var swing=Quaternion.AngleAxis(53,Vector3.forward);
                    p.position+=screen*(hinge-swing*hinge);
                }
            }
            else if (id=="Answer" && open && poses[lockIndex].scale.sqrMagnitude>0)
            {
                p=poses[lockIndex];
                p.position+=lockOffset+screen*new Vector3(.155f,0,-.015f);
                p.scale*=.52f;
            }
            else if (casting && id!="Staff" && p.scale.sqrMagnitude>.000001f)
            {
                p.position+=(goal-PreviewTarget)*u;
                if(id=="Splash" || id.StartsWith("Dust"))
                {
                    var center=id=="Splash" ? FlashPosition(goal) : goal;
                    p.position=center+screen*(p.position-goal);
                    p.rotation=screen*p.rotation;
                }
                else if (weak) p.scale*=.68f;
            }
            if (id!="Staff" && id!="Well" && id!="Splash" && !id.StartsWith("Dust"))
            {
                // Preserve the animated in-plane spin, keeping glyphs legible from either side.
                p.rotation=glyphRotation*p.rotation;
                if (id=="Latch" && open && !walking)
                    p.rotation=screen*Quaternion.AngleAxis(53,Vector3.forward)*Quaternion.AngleAxis(180,Vector3.up);
            }
            bool active=p.scale.sqrMagnitude>.000001f;
            if (t.gameObject.activeSelf!=active) t.gameObject.SetActive(active);
            if (active) p.Apply(t);
        }
    }
}
