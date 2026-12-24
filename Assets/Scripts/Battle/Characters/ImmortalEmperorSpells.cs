using System.Collections;
using System.IO;
using UnityEngine;

public sealed class ImmortalEmperorSpells : SampledBossSpells
{
    enum Clip { Walking=0, Arrival=1, Idle, Prepare, Edict, Reap, Phalanx, Judgment, Hit, Counter, Ascension, Sovereign, LastStand, Defeat }
    Clip clip;
    BattleCombatStats stats;
    BattleUnit victim;
    Transform aim;
    static readonly Vector3 PreviewTarget=new(0,.64f,1.34f);
    readonly System.Collections.Generic.List<Transform> standards = new();
    readonly System.Collections.Generic.List<BattleUnit> allies = new();
    int crest, halberd;
    readonly Vector3[] launchOffset = new Vector3[14];
    bool casting, ascended, landed;
    Vector3 impactPoint;
    float elapsed;
    int Frame => Mathf.Min(1+(int)(elapsed*30),clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length/30f;
    Clip Rest => ascended ? Clip.Sovereign : Clip.Idle;
    // The planted foot travels 0.013 local units per frame at 30 fps.
    public float WalkSpeed => .013f * 30f * Mathf.Abs(transform.lossyScale.z);
    const float BladeContact = .806f;

    Clip AttackClip(int attacks, bool counter)
    {
        if (counter) return Clip.Counter;
        if (attacks%3==2)
            return GetComponent<BossCombat>().Pattern.Phase==2 ? Clip.LastStand : Clip.Judgment;
        return (attacks%6) switch { 0=>Clip.Edict, 1=>Clip.Reap, _=>Clip.Phalanx };
    }

    static int Impact(Clip spell) => spell switch {
        Clip.Edict=>32, Clip.Reap=>26, Clip.Phalanx=>51, Clip.Judgment=>41,
        Clip.Counter=>22, _=>53
    };

    public float ApproachDistance(BattleUnit target, Vector3 approach, bool counter)
    {
        int attacks=GetComponent<BossCombat>().Attacks;
        var spell=AttackClip(attacks,counter);
        var shaft=clips[(int)spell][Impact(spell)-1][halberd];
        var contact=shaft.position+shaft.rotation*(Vector3.up*BladeContact);
        var chest=BattleFireball.Bone(target,HumanBodyBones.Chest) ?? BattleFireball.Bone(target,HumanBodyBones.Spine);
        float offset=chest ? Vector3.Dot(chest.position-target.transform.position,approach.normalized) : 0f;
        return Mathf.Max(.1f,contact.z*Mathf.Abs(transform.lossyScale.z)+offset);
    }

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<ImmortalEmperorSpells>()) return;
        var source=unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource=Resources.Load<TextAsset>("ImmortalEmperor");
        if (!source || !resource) { Debug.LogError("Missing Immortal Emperor model or motion data",unit); return; }
        var spells=unit.gameObject.AddComponent<ImmortalEmperorSpells>();
        using var br=new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br,source,"Boss_ImmortalEmperor");
        spells.halberd=System.Array.IndexOf(spells.labels,"Halberd");
        spells.crest=System.Array.IndexOf(spells.labels,"Crest");
        spells.LoadMotion(Resources.Load<TextAsset>("EmperorMotion"));
        source.localBounds=new Bounds(Vector3.up*.62f,Vector3.one*2.6f);
        spells.Play(Clip.Arrival);
    }

    // Keep the CL1 meshes and effect tracks. The IK bake uses their bind space.
    void LoadMotion(TextAsset asset)
    {
        if (!asset || halberd<0) throw new InvalidDataException("Missing EmperorMotion or Halberd");
        using var br=new BinaryReader(new MemoryStream(asset.bytes));
        if (br.ReadUInt32()!=0x31304549 || br.ReadInt32()!=boneCount || br.ReadInt32()!=9)
            throw new InvalidDataException("Invalid EmperorMotion rig");
        foreach (var id in new[]{Clip.Idle,Clip.Walking,Clip.Edict,Clip.Reap,Clip.Phalanx,
                                 Clip.Judgment,Clip.Hit,Clip.Counter,Clip.Defeat})
        {
            var label=br.ReadString();
            int count=br.ReadInt32();
            if (label!=(id==Clip.Defeat ? "Death" : id.ToString()) || count<=0)
                throw new InvalidDataException("Unexpected EmperorMotion track: "+label);
            int index=(int)id;
            if (id is Clip.Idle or Clip.Walking)
            {
                clips[index]=new Pose[count][];
                for (int f=0;f<count;f++) clips[index][f]=new Pose[nodes.Length];
            }
            if (count!=clips[index].Length)
                throw new InvalidDataException("Effect timing mismatch: "+label);
            foreach (var frame in clips[index])
            {
                for (int i=0;i<boneCount;i++) frame[i]=new Pose(br);
                frame[halberd]=new Pose(br);
            }
        }

        // Auxiliary spells retain their original effects and duration. Last Stand
        // lands at 53, two frames after the second Phalanx thrust.
        foreach (var id in new[]{Clip.Arrival,Clip.Prepare,Clip.Ascension,Clip.Sovereign,Clip.LastStand})
        {
            var frames=clips[(int)id];
            for (int f=0;f<frames.Length;f++)
            {
                var motion=id==Clip.LastStand ? clips[(int)Clip.Phalanx][Mathf.Max(0,f-2)]
                    : clips[(int)Clip.Idle][Mathf.RoundToInt(f*(clips[(int)Clip.Idle].Length-1f)/(frames.Length-1))];
                System.Array.Copy(motion,frames[f],boneCount);
                frames[f][halberd]=motion[halberd];
            }
        }
        // The leading ray starts at the old blade tip. Move the entire group
        // together at launch and fade the correction to zero at impact.
        foreach (var id in new[]{Clip.Edict,Clip.Reap,Clip.Phalanx,Clip.Judgment,Clip.Counter,Clip.LastStand})
        {
            int start=id switch { Clip.Edict=>15,Clip.Reap=>18,Clip.Counter=>12,Clip.LastStand=>36,_=>32 };
            int ray=System.Array.IndexOf(labels,id is Clip.Edict or Clip.Phalanx or Clip.LastStand ? "Lance0" : "Edge0");
            var launch=clips[(int)id][start-1];
            var shaft=launch[halberd];
            launchOffset[(int)id]=shaft.position+shaft.rotation*(Vector3.up*BladeContact)-launch[ray].position;
        }
    }

    void Play(Clip next)
    {
        clip=next;
        elapsed=0;
        Sample();
    }

    public override void React(BattleCharacterAnimator.Motion motion)
    {
        if (motion==BattleCharacterAnimator.Motion.Walking && !casting && clip!=Clip.Defeat)
        {
            if (clip!=Clip.Walking) Play(Clip.Walking);
            return;
        }
        if (clip==Clip.Walking) Play(Rest);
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
        elapsed+=Time.deltaTime * (clip == Clip.Walking ? WalkRate : 1f);
        if (clip==Clip.Defeat) { Sample(); return; }
        if (casting && ((!landed && (!victim || !victim.IsAlive)) || elapsed>Duration+1))
        {
            casting=false;
            victim=null;
            Play(Rest);
        }
        if (clip is Clip.Walking or Clip.Idle or Clip.Sovereign) elapsed%=Duration;
        else if (!casting && elapsed>=Duration) Play(Rest);
        if (!casting && !ascended && clip==Clip.Idle)
        {
            if (!stats) stats=GetComponent<BattleCombatStats>();
            if (stats && stats.HpPercent <= 50) { ascended=true; Play(Clip.Ascension); }
        }
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target,int attacks,bool defended,bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Ascension)
        {
            if (!this || !isActiveAndEnabled || !target || !target.IsAlive) yield break;
            yield return null;
        }
        if (!target || !target.IsAlive || clip==Clip.Defeat) yield break;
        landed=false;
        victim=target;
        aim=BattleFireball.Bone(target,HumanBodyBones.Chest) ?? BattleFireball.Bone(target,HumanBodyBones.Spine);
        casting=true;
        FindGuard();
        if (!counter)
        {
            Play(Clip.Prepare);
            while (this && isActiveAndEnabled && casting && elapsed<Duration) yield return null;
        }
        if (!this || !isActiveAndEnabled || !casting) yield break;
        var spell=AttackClip(attacks,counter);
        Play(spell);
        int impact=Impact(spell);
        while (this && isActiveAndEnabled && casting && Frame<impact) yield return null;
        if (!this || !casting || !victim || !victim.IsAlive) yield break;
        // Leave sparks at the impact point even if the hero falls.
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
            Clip.Edict=>(frame-15)/17f, Clip.Reap=>(frame-18)/8f,
            Clip.Phalanx=>(frame-32)/19f, Clip.Judgment=>(frame-32)/9f,
            Clip.Counter=>(frame-12)/10f, Clip.LastStand=>(frame-36)/17f,
            _=>0f
        };
    }


    void CollectGuard()
    {
        allies.Clear();
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var unit in root.GetComponentsInChildren<BattleUnit>())
                if (unit.gameObject!=gameObject && unit.Team==BattleUnit.Side.Enemy && unit.IsAlive)
                    allies.Add(unit);
    }

    void FindGuard()
    {
        CollectGuard();
        while (standards.Count<allies.Count)
            standards.Add(Instantiate(nodes[crest], transform, false));
    }

    void Sample()
    {
        if (UseAnimatorPose(clip==Clip.Defeat)) return;
        var world=landed && casting ? impactPoint : victim ? (aim ? aim.position :
            victim.transform.position+Vector3.up*2.5f) : transform.TransformPoint(PreviewTarget);
        var goal=transform.InverseTransformPoint(world);
        var poses=clips[(int)clip][Frame-1];
        float u=Mathf.Clamp01(Travel(Frame));
        var camera=Camera.main;
        var screen=camera ? Quaternion.Inverse(transform.rotation)*camera.transform.rotation : Quaternion.identity;
        for (int j=0;j<standards.Count;j++)
        {
            var banner=standards[j];
            bool show=casting && clip==Clip.Prepare && j<allies.Count && allies[j] && allies[j].IsAlive;
            banner.gameObject.SetActive(show);
            if (!show) continue;
            banner.position=allies[j].transform.position+Vector3.up*transform.lossyScale.y;
            banner.localRotation=screen*Quaternion.Euler(90,0,0);
            banner.localScale=Vector3.one*Mathf.Sin(Mathf.PI*(Frame-1)/23);
        }
        for (int i=0;i<nodes.Length;i++)
        {
            var t=nodes[i];
            var p=poses[i];
            if (i<boneCount) { p.Apply(t); continue; }
            var id=labels[i];
            if (id=="Sun" || id=="Seal")
            {
                if (ascended && clip!=Clip.Ascension && clip!=Clip.Defeat)
                    p=clips[(int)Clip.Sovereign][(int)(Time.time*30)%clips[(int)Clip.Sovereign].Length][i];
                if (id=="Sun")
                {
                    p.position=screen*new Vector3(.045f,0,.2f)+Vector3.up*.885f;
                    p.rotation=screen*Quaternion.Euler(0,0,Time.time*45)*Quaternion.Euler(90,0,0);
                }
            }
            else if (id=="Crest") p.rotation=screen*Quaternion.Euler(90,0,0);
            else if (casting && id!="Halberd" && p.scale.sqrMagnitude>.000001f)
            {
                p.position+=(goal-PreviewTarget)*u;
                if (id.StartsWith("Lance") || id.StartsWith("Edge"))
                    p.position+=launchOffset[(int)clip]*(1-u);
                if (id.StartsWith("Lance"))
                {
                    // Local forward is the spear point. Aim each ray at the moving chest.
                    var direction=goal-p.position;
                    if (direction.sqrMagnitude>.000001f)
                        p.rotation=Quaternion.FromToRotation(Vector3.forward,direction.normalized);
                    p.scale*=Mathf.Clamp01((1-u)*7);
                }
                if (id=="Splash" || id.StartsWith("Shard"))
                {
                    p.position=goal+screen*(p.position-goal);
                    p.rotation=screen*p.rotation;
                }
            }
            bool active=p.scale.sqrMagnitude>.000001f;
            if (t.gameObject.activeSelf!=active) t.gameObject.SetActive(active);
            if (active) p.Apply(t);
        }
    }
}
