using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Sampled Blender rig. Body, covers and spells share the same 30 Hz clock.
// Spell geometry is retargeted after sampling, without changing the combat roll.
public sealed class LibrarianSpells : SampledBossSpells
{
    enum Clip { Arrival=1, Idle, Prepare, Letters, Storm, Drain, Story, Hit, Seal, Ascend, Hover, Double, Defeat }
    float opening = 1f;
    Vector3 carryPosition;
    Quaternion carryRotation;
    readonly Transform[] glyphs = new Transform[7];
    Transform aim;
    BattleUnit victim;
    BattleCombatStats stats;
    int skull;
    Clip clip;
    float elapsed;
    bool ascended, casting, breakSeal;
    int defenses;
    int Frame => Mathf.Min(1 + (int)(elapsed * 30), clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length / 30f;

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<LibrarianSpells>()) return;
        var source = unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource = Resources.Load<TextAsset>("Librarian");
        if (!source || !resource) { Debug.LogError("Missing librarian model or motion data", unit); return; }
        var spells = unit.gameObject.AddComponent<LibrarianSpells>();
        using var br = new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br, source, "Boss_CursedLibrarian");
        spells.skull=System.Array.IndexOf(spells.labels,"Skull");
        for (int i=0;i<spells.glyphs.Length;i++)
            spells.glyphs[i]=spells.transform.Find("Glyph"+i);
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
        if (moving!=walking) SetWalking(moving);
        if (motion == BattleCharacterAnimator.Motion.Death)
        {
            casting=false;
            victim=null;
            if (clip!=Clip.Defeat) Play(Clip.Defeat);
        }
        else if (motion == BattleCharacterAnimator.Motion.Hit)
        {
            casting=false;
            victim=null;
            Play(Clip.Hit);
        }
        else if (motion == BattleCharacterAnimator.Motion.Idle && clip==Clip.Defeat) Play(Clip.Arrival);
    }

    void LateUpdate()
    {
        elapsed+=Time.deltaTime;
        if (clip==Clip.Defeat) { Sample(); return; }
        if (casting && (!victim || !victim.IsAlive || elapsed>Duration+1f))
        {
            casting=false;
            Play(ascended ? Clip.Hover : Clip.Idle);
        }
        if (elapsed>=Duration && !casting)
        {
            if (breakSeal) { breakSeal=false; Play(Clip.Seal); }
            else Play(ascended ? Clip.Hover : Clip.Idle);
        }
        if (!casting && !ascended && clip==Clip.Idle)
        {
            if (!stats) stats=GetComponent<BattleCombatStats>();
            if (stats && stats.Hp>0 && stats.HpPercent<=50) { ascended=true; Play(Clip.Ascend); }
        }
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target, int attacks, bool defended, bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Ascend or Clip.Seal)
        {
            if (!this || !isActiveAndEnabled || !target || !target.IsAlive) yield break;
            yield return null;
        }
        if (!target || !target.IsAlive || clip==Clip.Defeat) yield break;
        victim=target;
        aim=BattleFireball.Bone(target,HumanBodyBones.Chest) ?? BattleFireball.Bone(target,HumanBodyBones.Spine);
        casting=true;
        if (!counter)
        {
            Play(Clip.Prepare);
            while (this && isActiveAndEnabled && casting && elapsed<Duration) yield return null;
        }
        if (!this || !isActiveAndEnabled || !casting) yield break;
        var spell = attacks%3==2 ? (ascended ? Clip.Double : Clip.Drain)
            : ((attacks-attacks/3)%3) switch { 0=>Clip.Letters, 1=>Clip.Storm, _=>Clip.Story };
        if (counter) spell=Clip.Letters;
        Play(spell);
        int impact=spell switch { Clip.Letters=>32, Clip.Storm=>42, Clip.Story=>67, Clip.Double=>40, _=>37 };
        while (this && isActiveAndEnabled && casting && Frame<impact) yield return null;
        if (!this || !isActiveAndEnabled || !casting) yield break;
        GameSounds.Play(counter ? GameSounds.Bank?.Counter : GameSounds.Bank?.Attack);
        if (defended && ++defenses==3) { defenses=0; breakSeal=true; }
    }

    public override IEnumerator Recover()
    {
        while (this && isActiveAndEnabled && casting && elapsed<Duration) yield return null;
        casting=false;
        victim=null;
    }

    void Sample()
    {
        if (UseAnimatorPose(clip==Clip.Defeat)) return;
        var poses=clips[(int)clip][Frame-1];
        if (walking && hand)
        {
            opening=0;
            carryPosition=transform.InverseTransformPoint(hand.position)+
                transform.InverseTransformDirection(hand.up)*.025f+Vector3.left*.025f;
            // The book extends along local -X, with the spine along Z.
            carryRotation=Quaternion.LookRotation(Vector3.forward,Vector3.left);
        }
        else if (opening<1)
            opening=Mathf.MoveTowards(opening,1,Time.deltaTime/.32f);
        float unfold=Mathf.SmoothStep(0,1,opening);
        var book=poses[boneCount].position;
        var destination = victim ? transform.InverseTransformPoint(aim ? aim.position :
            victim.transform.position + Vector3.up*2.5f) : book+Vector3.forward;
        var delta=destination-book;
        var face=delta.sqrMagnitude>.0001f ? Quaternion.LookRotation(delta) : Quaternion.identity;
        for (int i=0;i<nodes.Length;i++)
        {
            var t=nodes[i];
            var p=poses[i];
            if (i>=boneCount)
            {
                if (unfold<1 && i<boneCount+5)
                {
                    p.position=Vector3.Lerp(carryPosition,p.position,unfold);
                    // Use the authored closed pose to avoid opposite hinge rotations.
                    var closed=clips[(int)Clip.Arrival][0];
                    var hinge=Quaternion.Inverse(closed[boneCount].rotation)*closed[i].rotation;
                    p.rotation=Quaternion.Slerp(carryRotation*hinge,p.rotation,unfold);
                }
                else if (i>=boneCount+5) p.scale*=unfold;
                bool visible=p.scale.sqrMagnitude>.000001f;
                if (t.gameObject.activeSelf!=visible) t.gameObject.SetActive(visible);
                if (!visible) continue;
                if (labels[i].StartsWith("Radiance")) t.GetComponent<Light>().intensity=4*p.scale.x;
                if (casting && i>=boneCount+5)
                    Retarget(labels[i],ref p,book,delta,face,poses[skull].position);
            }
            p.Apply(t);
        }
        if (casting && (clip==Clip.Letters || clip==Clip.Double))
        {
            var camera=Camera.main;
            if (!camera) return;
            // Blender text reads along -X and has its top towards -Z.
            var rotation=Quaternion.LookRotation(-camera.transform.up,-camera.transform.forward);
            foreach (var glyph in glyphs)
                if (glyph && glyph.gameObject.activeSelf) glyph.rotation=rotation;
        }
    }

    // Preserve the Blender arcs near the book and close the spread at the hero.
    void Retarget(string id, ref Pose p, Vector3 book, Vector3 delta, Quaternion face, Vector3 skullPoint)
    {
        var v=p.position-book;
        if (id.StartsWith("Glyph") || id.StartsWith("Ray") || id.StartsWith("Page") ||
            id.StartsWith("Script") || id.StartsWith("Edge") || id.StartsWith("Soul"))
        {
            float reach=id.StartsWith("Soul") ? .78f : clip==Clip.Storm ? 1.15f : 1.08f;
            float u=Mathf.Clamp01(v.z/reach*1.08f);
            p.position=book+delta*u+face*new Vector3(v.x,v.y,0)*(1-u*u);
            p.rotation=face*p.rotation;
        }
        else if (id.StartsWith("Claw") || id.StartsWith("Vein"))
        {
            float u=Mathf.Clamp01(p.scale.x);
            var length=delta*u;
            length+=face*Vector3.right*(Mathf.Sign(v.x)*.045f*u);
            p.position=book+length;
            p.rotation=length.sqrMagnitude>.000001f ? Quaternion.LookRotation(length) : face;
            p.scale.z=length.magnitude/.74f;
        }
        else if (clip==Clip.Story && (id=="Skull" || id=="Jaw" || id.StartsWith("Eye") ||
            id.StartsWith("Horn") || id.StartsWith("Tooth") || id.StartsWith("Wisp")))
        {
            var path=skullPoint-book;
            float u=Mathf.Clamp01(path.z/.827f);
            var head=delta*u+face*new Vector3(path.x,path.y,0)*(1-u);
            if (id.StartsWith("Wisp"))
            {
                p.position=book;
                p.rotation=head.sqrMagnitude>.000001f ? Quaternion.LookRotation(-head) : face;
                p.scale.z=head.magnitude;
            }
            else
            {
                p.position=book+head+face*(p.position-skullPoint);
                p.rotation=face*p.rotation;
            }
        }
    }
}
