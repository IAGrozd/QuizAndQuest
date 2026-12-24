using System.Collections;
using System.IO;
using UnityEngine;

public sealed class MadPainterSpells : SampledBossSpells
{
    enum Clip { Arrival=1, Idle, Prepare, Bolt, Slash, WolfSketch, PaintWall, Hit, Counter, Portrait, Duet, Spectrum, Defeat }
    Clip clip;
    BattleCombatStats stats;
    BattleUnit victim;
    Transform aim;
    Transform portrait, leftHand;
    Transform[] echo;
    int brush, paletteIndex, frameIndex;
    static readonly Vector3 PreviewTarget=new(0,.64f,1.34f);
    bool casting, ascended, landed;
    Vector3 impactPoint;
    float elapsed;
    int Frame => Mathf.Min(1+(int)(elapsed*30),clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length/30f;
    Clip Rest => ascended ? Clip.Duet : Clip.Idle;

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<MadPainterSpells>()) return;
        var source=unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource=Resources.Load<TextAsset>("MadPainter");
        if (!source || !resource) { Debug.LogError("Missing Mad Painter model or motion data",unit); return; }
        var spells=unit.gameObject.AddComponent<MadPainterSpells>();
        using var br=new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br,source,"Boss_MadPainter");
        spells.BuildPortrait(source);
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
            if (moving) leftHand=BattleFireball.Bone(GetComponent<BattleUnit>(),HumanBodyBones.LeftHand);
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
            if (stats && stats.Hp>0 && stats.HpPercent<=50) { ascended=true; Play(Clip.Portrait); }
        }
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target,int attacks,bool defended,bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Portrait)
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
        // Keep ranged and melee turns aligned with BossCombat.Ranged.
        var spell=(attacks%3) switch {
            0=>attacks%6==0 ? Clip.Bolt : Clip.WolfSketch,
            1=>attacks%6==1 ? Clip.Slash : Clip.PaintWall, _=>Clip.Spectrum };
        if (counter) spell=Clip.Counter;
        Play(spell);
        int impact=spell switch {
            Clip.Bolt=>32, Clip.Slash=>26, Clip.WolfSketch=>51, Clip.PaintWall=>41,
            Clip.Counter=>22, _=>53
        };
        while (this && isActiveAndEnabled && casting && Frame<impact) yield return null;
        if (!this || !casting || !victim || !victim.IsAlive) yield break;
        // Leave paint at the impact point even if the hero falls.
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


    // The painted double has no BattleUnit, animator, weapon logic or hit callback.
    void BuildPortrait(SkinnedMeshRenderer source)
    {
        brush=System.Array.IndexOf(labels,"Brush");
        paletteIndex=System.Array.IndexOf(labels,"Palette");
        frameIndex=System.Array.IndexOf(labels,"Frame");
        portrait=nodes[System.Array.IndexOf(labels,"Echo")];
        portrait.GetComponent<MeshRenderer>().enabled=false;
        echo=new Transform[nodes.Length];
        var bones=new Transform[boneCount];
        for (int i=0;i<boneCount;i++)
        {
            var t=new GameObject("Ink_"+i).transform;
            t.SetParent(portrait,false);
            echo[i]=bones[i]=t;
        }
        var copy=portrait.gameObject.AddComponent<SkinnedMeshRenderer>();
        copy.sharedMesh=source.sharedMesh;
        copy.bones=bones;
        copy.rootBone=portrait;
        copy.localBounds=source.localBounds;
        var ink=transform.Find("Wolf").GetComponent<MeshRenderer>().sharedMaterial;
        copy.sharedMaterial=ink;
        for (int i=boneCount;i<nodes.Length;i++)
        {
            if (nodes[i]==portrait || i==frameIndex) continue;
            var t=Instantiate(nodes[i],portrait,false);
            t.name="Echo_"+labels[i];
            echo[i]=t;
        }
    }

    static bool IsFlight(string id)
    {
        return !(id=="Brush" || id=="Palette" || id.StartsWith("Pigment") ||
            id.StartsWith("Load") || id=="Frame" || id=="Echo");
    }

    float Travel(int frame)
    {
        return clip switch {
            Clip.Bolt=>(frame-15)/17f, Clip.Slash=>(frame-18)/8f,
            Clip.WolfSketch=>(frame-32)/19f, Clip.PaintWall=>(frame-32)/9f,
            Clip.Counter=>(frame-12)/10f, Clip.Spectrum=>(frame-36)/17f,
            _=>0f
        };
    }

    void Draw(Transform[] rig,int frame,Vector3 goal,bool doubleImage)
    {
        var poses=MotionFrame((int)clip,frame);
        float u=Mathf.Clamp01(Travel(frame));
        var camera=Camera.main;
        var screen=camera ? Quaternion.Inverse(transform.rotation)*camera.transform.rotation : Quaternion.identity;
        for (int i=0;i<rig.Length;i++)
        {
            var t=rig[i];
            if (!t) continue;
            var p=poses[i];
            if (i<boneCount) { p.Apply(t); continue; }
            var id=labels[i];
            if (walking && clips[0]==null && hand)
            {
                if (i==brush)
                {
                    p.position=transform.InverseTransformPoint(hand.position)+Vector3.left*.028f;
                    p.rotation=Quaternion.Euler(25,0,20);
                }
                else if (leftHand && (i==paletteIndex || id.StartsWith("Pigment")))
                {
                    p.position+=transform.InverseTransformPoint(leftHand.position)-poses[paletteIndex].position;
                }
                else p.scale=Vector3.zero;
            }
            else if ((t==portrait || i==frameIndex) && ascended && clip!=Clip.Portrait && clip!=Clip.Defeat)
                p=clips[(int)Clip.Duet][0][i];
            bool active=p.scale.sqrMagnitude>.000001f;
            if (t.gameObject.activeSelf!=active) t.gameObject.SetActive(active);
            if (!active) continue;
            if (casting && IsFlight(id))
            {
                p.position+=(goal-PreviewTarget)*u;
                if (id.StartsWith("Stripe"))
                {
                    // Fan the seven strokes across the camera plane, converging at contact.
                    float offset=(3-(id[6]-'0'))*.06f*(1f-u);
                    p.position+=(screen*Vector3.right-Vector3.right)*offset;
                    p.rotation=screen*p.rotation;
                }
                if (id=="Splash" || id.StartsWith("Fleck"))
                {
                    var center=id=="Splash" && !doubleImage ? FlashPosition(goal) : goal;
                    p.position=center+screen*(p.position-goal);
                    p.rotation=screen*p.rotation;
                }
                if (doubleImage) p.scale*=.64f;
            }
            p.Apply(t);
        }
    }

    void Sample()
    {
        if (UseAnimatorPose(clip==Clip.Defeat)) return;
        var world=landed && casting ? impactPoint : victim ? (aim ? aim.position :
            victim.transform.position+Vector3.up*2.5f) : transform.TransformPoint(PreviewTarget);
        Draw(nodes,Frame,transform.InverseTransformPoint(world),false);
        if (portrait.gameObject.activeSelf)
            Draw(echo,Mathf.Max(1,Frame-5),portrait.InverseTransformPoint(world),true);
    }
}
