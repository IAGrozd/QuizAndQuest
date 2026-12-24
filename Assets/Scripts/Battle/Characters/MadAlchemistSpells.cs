using System.Collections;
using System.IO;
using UnityEngine;

public sealed class MadAlchemistSpells : SampledBossSpells
{
    enum Clip { Arrival=1, Idle, Prepare, Acid, Explosive, Frost, Unstable, Hit, Counter, Drink, Volatile, TwinMix, Defeat }
    Clip clip;
    BattleCombatStats stats;
    BattleUnit victim;
    Transform aim;
    readonly int[] phials=new int[4];
    bool casting, ascended, landed;
    Vector3 impactPoint;
    float elapsed;
    int Frame => Mathf.Min(1+(int)(elapsed*30),clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length/30f;
    Clip Rest => ascended ? Clip.Volatile : Clip.Idle;

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<MadAlchemistSpells>()) return;
        var source=unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource=Resources.Load<TextAsset>("MadAlchemist");
        if (!source || !resource) { Debug.LogError("Missing Mad Alchemist model or motion data",unit); return; }
        var spells=unit.gameObject.AddComponent<MadAlchemistSpells>();
        using var br=new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br,source,"Boss_MadAlchemist");
        for (int i=0;i<4;i++) spells.phials[i]=System.Array.IndexOf(spells.labels,"Phial"+i);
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
            if (stats && stats.Hp>0 && stats.HpPercent<=50) { ascended=true; Play(Clip.Drink); }
        }
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target,int attacks,bool defended,bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Drink)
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
        // A combined reaction is a single combat roll even when two vials fly.
        var spell=(attacks%4) switch {
            0 => Clip.Acid, 1 => Clip.Acid, 2 => Clip.Frost, _ => Clip.Unstable
        };
        if (ascended && attacks%2==0 && attacks>=4) spell=Clip.TwinMix;
        if (!defended && GetComponent<BossCombat>().Pattern.Explodes(target.Slot + 1)) spell=Clip.Explosive;
        if (counter) spell=Clip.Counter;
        Play(spell);
        int impact=spell switch {
            Clip.Acid=>35, Clip.Explosive=>43, Clip.Frost=>39, Clip.Unstable=>54,
            Clip.Counter=>23, _=>56
        };
        while (this && isActiveAndEnabled && casting && Frame<impact) yield return null;
        if (!this || !casting || !victim || !victim.IsAlive) yield break;
        // The last vial shatters in world space even if damage detaches the target.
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

    // Retarget each stream independently. The launch pose is the exact palm or staff
    // location sampled in Blender, even after the throwing arm has swung back.
    internal static int ReleaseFrame(int action,int color) => (Clip)action switch {
        Clip.Acid=>17, Clip.Explosive=>25, Clip.Frost=>20, Clip.Unstable=>36,
        Clip.Counter=>10, Clip.TwinMix=>color==1 ? 15 : 40, _=>0
    };

    void AimStream(string id, ref Pose p, Vector3 goal)
    {
        bool foam=id.StartsWith("Foam");
        bool bottle=id.StartsWith("Phial");
        bool shock=id.StartsWith("Shock");
        bool spray=id.StartsWith("Spray");
        if (!(foam || bottle || shock || spray || id=="Flash")) return;
        int color=foam ? id[4]-'0' : id=="Flash" ? 0 : id[5]-'0';
        if (id=="Flash")
        {
            p.position=FlashPosition(goal);
            return;
        }
        int start=ReleaseFrame((int)clip,color);
        if (start==0 || Frame<start) return;
        var source=clips[(int)clip][start-1][phials[color]].position;
        var direction=goal-source;
        var facing=direction.sqrMagnitude>.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
        var offset=p.position-source;
        // Blender's preview path ends 1.26 units forward and .12 below release.
        float u=bottle || foam ? Mathf.Clamp01(offset.z/1.26f) : 1f;
        var arc=offset-new Vector3(0,-.12f,1.26f)*u;
        p.position=source+direction*u+facing*arc;
        if (clip==Clip.Counter && (foam || bottle))
        {
            // A melee attacker can be closer than the length of the raised staff.
            p.position+=Vector3.up*(1.44f*u*(1-u));
            if (bottle) p.scale*=1.24f;
        }
        if (shock) p.scale*=1.45f;
        if (spray && Camera.main)
        {
            var viewer=Quaternion.Inverse(transform.rotation)*Camera.main.transform.rotation;
            p.position=goal+viewer*new Vector3(arc.x,arc.y,arc.z*.3f)*1.24f;
            p.rotation=viewer*p.rotation;
            return;
        }
        p.rotation=facing*p.rotation;
        if (shock && Camera.main)
            p.rotation=Quaternion.Inverse(transform.rotation)*Camera.main.transform.rotation*Quaternion.Euler(90,0,0);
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
                if (id=="RetortStaff")
                {
                    p.position=transform.InverseTransformPoint(hand.position)+Vector3.left*.035f;
                    p.rotation=Quaternion.Euler(32,0,16);
                }
                else p.scale=Vector3.zero;
            }
            bool active=p.scale.sqrMagnitude>.000001f;
            if (t.gameObject.activeSelf!=active) t.gameObject.SetActive(active);
            if (!active) continue;
            if (casting) AimStream(id,ref p,goal);
            p.Apply(t);
        }
    }
}
