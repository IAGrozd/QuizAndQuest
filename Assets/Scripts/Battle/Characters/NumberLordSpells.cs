using System.Collections;
using System.IO;
using UnityEngine;

public sealed class NumberLordSpells : SampledBossSpells
{
    enum Clip { Arrival=1, Idle, Prepare, Barrage, Multiply, Divide, Overload, Hit, Counter, Ascend, Orbit, Compound, Defeat }
    Clip clip;
    BattleCombatStats stats;
    BattleUnit victim;
    Transform aim;
    int core;
    bool casting, ascended;
    float elapsed;
    int Frame => Mathf.Min(1+(int)(elapsed*30),clips[(int)clip].Length);
    float Duration => clips[(int)clip].Length/30f;
    Clip Rest => ascended ? Clip.Orbit : Clip.Idle;

    public static void Install(BattleUnit unit)
    {
        if (unit.GetComponent<NumberLordSpells>()) return;
        var source=unit.GetComponentInChildren<SkinnedMeshRenderer>();
        var resource=Resources.Load<TextAsset>("NumberLord");
        if (!source || !resource) { Debug.LogError("Missing Number Lord model or motion data",unit); return; }
        var spells=unit.gameObject.AddComponent<NumberLordSpells>();
        using var br=new BinaryReader(new MemoryStream(resource.bytes));
        spells.LoadRig(br,source,"Boss_NumberLord");
        spells.core=System.Array.IndexOf(spells.labels,"Core");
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
        if (casting && (!victim || !victim.IsAlive || elapsed>Duration+1))
        {
            casting=false;
            victim=null;
            Play(Rest);
        }
        if (!casting && elapsed>=Duration) Play(Rest);
        if (!casting && !ascended && !walking && clip==Clip.Idle)
        {
            if (!stats) stats=GetComponent<BattleCombatStats>();
            if (stats && stats.Hp>0 && stats.HpPercent<=50) { ascended=true; Play(Clip.Ascend); }
        }
        Sample();
    }

    public override IEnumerator Cast(BattleUnit target,int attacks,bool defended,bool counter=false)
    {
        while (clip is Clip.Arrival or Clip.Ascend)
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
        // Match BossCombat's light, medium and triple strikes. A counter never advances that cycle.
        var spell=(attacks%3) switch {
            0 => Clip.Barrage,
            1 => attacks%6==1 ? Clip.Multiply : Clip.Divide,
            _ => ascended ? Clip.Compound : Clip.Overload
        };
        if (counter) spell=Clip.Counter;
        Play(spell);
        int impact=spell switch {
            Clip.Barrage=>25, Clip.Multiply=>37, Clip.Divide=>34, Clip.Overload=>57,
            Clip.Counter=>26, _=>53
        };
        while (this && isActiveAndEnabled && casting && Frame<impact) yield return null;
        if (this && casting) GameSounds.Play(counter ? GameSounds.Bank?.Counter : GameSounds.Bank?.Attack);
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
        var poses=MotionFrame((int)clip,Frame);
        var origin=poses[core].position;
        var goal=victim ? transform.InverseTransformPoint(aim ? aim.position :
            victim.transform.position+Vector3.up*2.5f) : origin+Vector3.forward;
        var direction=goal-origin;
        var face=direction.sqrMagnitude>.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
        var cam=Camera.main;
        var billboard=cam ? Quaternion.Inverse(transform.rotation)*
            Quaternion.LookRotation(-cam.transform.up,-cam.transform.forward) : Quaternion.identity;
        var screenUp=cam ? transform.InverseTransformDirection(cam.transform.up) : Vector3.up;
        var screenRight=cam ? transform.InverseTransformDirection(cam.transform.right) : Vector3.right;
        for (int i=0;i<nodes.Length;i++)
        {
            var t=nodes[i];
            var p=poses[i];
            if (i<boneCount) { p.Apply(t); continue; }
            var id=labels[i];
            if (walking && clips[0]==null && hand)
            {
                if (id=="Compass")
                {
                    p.position=transform.InverseTransformPoint(hand.position)+Vector3.left*.04f;
                    p.rotation=Quaternion.Euler(38,0,12);
                }
                else p.scale=Vector3.zero;
            }
            bool active=p.scale.sqrMagnitude>.000001f;
            if (t.gameObject.activeSelf!=active) t.gameObject.SetActive(active);
            if (!active) continue;
            bool sign=id.StartsWith("Sign");
            bool bolt=id.StartsWith("Bolt");
            if (sign) p.scale*=1.32f;
            if (cam && (sign || bolt || id.StartsWith("Orbit"))) p.rotation=billboard;
            if (casting && (bolt || id.StartsWith("Tail") || (sign && id!="Sign5" && id!="Sign6")))
            {
                var offset=p.position-origin;
                float u=Mathf.Clamp01(offset.z/1.03f);
                var arc=face*new Vector3(offset.x,offset.y,0)*(1-u);
                float spread=Mathf.Sin(Mathf.PI*u);
                if (clip is Clip.Multiply or Clip.Divide or Clip.Overload or Clip.Compound)
                {
                    // Fan the volley in screen space, then regroup on the selected chest.
                    if (sign)
                        arc=screenUp*(clip is Clip.Overload or Clip.Compound ? .23f : .07f)*spread;
                    else
                    {
                        int digit=id[id.Length-1]-'0';
                        int row=clip==Clip.Compound ? digit%3 : digit;
                        float step=clip==Clip.Compound ? row-1f : row-2.5f;
                        float height=clip==Clip.Divide ? (row<3 ? -.15f : .15f) : step*.083f;
                        float width=clip==Clip.Divide ? (row%3-1)*.142f : (row%2==0 ? -.061f : .061f);
                        if (clip==Clip.Overload) height-=.105f;
                        arc=(screenUp*height+screenRight*width)*spread;
                    }
                }
                p.position=origin+direction*u+arc;
                if (!bolt && !sign) p.rotation=face;
            }
            if (id=="Burst")
            {
                p.position=FlashPosition(goal);
                p.rotation=face*Quaternion.Euler(90,0,0);
            }
            p.Apply(t);
        }
    }
}
