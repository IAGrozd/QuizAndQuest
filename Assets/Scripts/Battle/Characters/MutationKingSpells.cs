using System.Collections;
using System.IO;
using UnityEngine;

public sealed class MutationKingSpells : SampledBossSpells
{
    enum Clip { Arrival=1, Idle, Prepare, Rend, Spit, BoneArmor, Reap, Hit, Counter, Regenerate, Apex, Frenzy, Defeat }
    Clip clip;
    BattleUnit victim;
    Transform aim, walkLeft, walkRight;
    // Mixamo upper-arm indices in the exported KingBody rig.
    const int LeftArm=9, RightArm=38;
    public bool Transforming => isActiveAndEnabled && clip==Clip.Regenerate;
    bool casting, ascended, landed;
    Vector3 impactPoint;
    float elapsed;
    int Frame => Mathf.Min(1+(int)(elapsed*30),clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length/30f;
    Clip Rest => ascended ? Clip.Apex : Clip.Idle;

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<MutationKingSpells>()) return;
        var source=unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource=Resources.Load<TextAsset>("MutationKing");
        if (!source || !resource) { Debug.LogError("Missing Mutation King model or motion data",unit); return; }
        var spells=unit.gameObject.AddComponent<MutationKingSpells>();
        using var br=new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br,source,"Boss_MutationKing");
        spells.Play(Clip.Arrival);
    }

    void Play(Clip next)
    {
        clip=next;
        elapsed=0;
        Sample();
    }

    // The combat layer has already restored HP. Never infer this transition from
    // the next HP sample, which is back at maximum even on a lethal blow.
    public void BeginMutation()
    {
        if (ascended || clip==Clip.Defeat) return;
        ascended=true;
        casting=false;
        victim=null;
        if (walking) SetWalking(false);
        Play(Clip.Regenerate);
    }

    public override void React(BattleCharacterAnimator.Motion motion)
    {
        if (Transforming && motion!=BattleCharacterAnimator.Motion.Death) return;
        bool moving=motion==BattleCharacterAnimator.Motion.Walking;
        if (moving!=walking)
        {
            SetWalking(moving);
            if (moving && ascended)
            {
                var unit=GetComponent<BattleUnit>();
                walkLeft=BattleFireball.Bone(unit,HumanBodyBones.LeftUpperArm);
                walkRight=BattleFireball.Bone(unit,HumanBodyBones.RightUpperArm);
            }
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
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target,int attacks,bool defended,bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Regenerate)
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
        var spell=(attacks%4) switch {
            0 => Clip.Rend, 1 => Clip.Spit, 2 => Clip.BoneArmor, _ => Clip.Reap
        };
        if (attacks%3==2) spell=ascended ? Clip.Frenzy : Clip.Reap;
        if (counter) spell=Clip.Counter;
        Play(spell);
        int impact=spell switch {
            Clip.Rend=>25, Clip.Spit=>32, Clip.BoneArmor=>43, Clip.Reap=>28,
            Clip.Counter=>18, _=>37
        };
        while (this && isActiveAndEnabled && casting && Frame<impact) yield return null;
        if (!this || !casting || !victim || !victim.IsAlive) yield break;
        // Keep the hit at the contact point if the hero falls or dodges away.
        impactPoint=aim ? aim.position : victim.transform.position+Vector3.up*2.5f;
        landed=true;
        GameSounds.Play(counter ? GameSounds.Bank?.Counter : GameSounds.Bank?.Attack);
    }

    public override IEnumerator Recover()
    {
        while (this && isActiveAndEnabled && (Transforming || casting && elapsed<Duration)) yield return null;
        casting=false;
        victim=null;
    }


    // Preserve each authored launch position and arc, shifting the endpoint
    // from the Blender preview dummy to the selected hero in local space.
    void AimStream(string id, ref Pose p, Vector3 goal)
    {
        var offset=goal-new Vector3(0,.62f,1.34f);
        if (id=="Wound" || id=="Toxin" || id.StartsWith("Sting"))
        {
            p.position+=offset;
            if (Camera.main)
            {
                var view=Quaternion.Inverse(transform.rotation)*Camera.main.transform.rotation;
                var center=id=="Wound" || id=="Toxin" ? FlashPosition(goal) : goal;
                p.position=center+view*(p.position-goal);
                p.rotation=view*p.rotation;
            }
            return;
        }
        float u;
        if (id.StartsWith("Cut")) u=(Frame-(clip==Clip.Frenzy ? 14 : 18))/7f;
        else if (id=="Slash") u=(Frame-(clip==Clip.Frenzy ? 30 : clip==Clip.Counter ? 11 : 21))/7f;
        else if (id=="Venom") u=(Frame-18)/14f;
        else if (id.StartsWith("Drop")) u=(Frame-18)/14f-.027f*int.Parse(id.Substring(4));
        else if (id.StartsWith("Dart")) u=(Frame-31)/12f;
        else return;
        p.position+=offset*Mathf.Clamp01(u);
    }

    void Sample()
    {
        if (UseAnimatorPose(clip==Clip.Defeat)) return;
        var poses=MotionFrame((int)clip,Frame);
        var goal=landed && casting ? transform.InverseTransformPoint(impactPoint) :
            victim ? transform.InverseTransformPoint(aim ? aim.position :
            victim.transform.position+Vector3.up*2.5f) : Vector3.zero;
        for (int i=0;i<nodes.Length;i++)
        {
            var t=nodes[i];
            var p=poses[i];
            if (i<boneCount) { p.Apply(t); continue; }
            var id=labels[i];
            if (walking && clips[0]==null && hand)
            {
                if (id=="Reaper")
                {
                    p.position=transform.InverseTransformPoint(hand.position)+Vector3.left*.035f;
                    p.rotation=Quaternion.Euler(26,0,22);
                }
                else p.scale=Vector3.zero;
            }
            // The one-shot clips are shared by both forms. Keep the evolved
            // shoulder plates attached when switching clips or locomotion rigs.
            if (ascended && id.StartsWith("Horn") && clip is not (Clip.Regenerate or Clip.Defeat))
            {
                bool left=id[4]<'5';
                int joint=left ? LeftArm : RightArm;
                var anchor=left ? walkLeft : walkRight;
                var rest=clips[(int)Clip.Apex][0];
                p=rest[i];
                p.position+=(walking && clips[0]==null && anchor ? transform.InverseTransformPoint(anchor.position)
                    : poses[joint].position)-rest[joint].position;
            }
            if (clip==Clip.Regenerate && (id.StartsWith("Vein") || id.StartsWith("Petal")))
            {
                float peel=Mathf.SmoothStep(0,1,(Frame-49)/13f);
                p.scale=Vector3.Scale(p.scale,new Vector3(.84f,.84f,.96f))*(1-.5f*peel);
                p.position=p.position*.48f+Vector3.up*(.14f*peel);
            }
            bool active=p.scale.sqrMagnitude>.000001f;
            if (t.gameObject.activeSelf!=active) t.gameObject.SetActive(active);
            if (!active) continue;
            if (casting) AimStream(id,ref p,goal);
            p.Apply(t);
        }
    }
}
