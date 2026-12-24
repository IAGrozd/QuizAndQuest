using System.IO;
using UnityEngine;

public abstract partial class SampledBossSpells
{
    internal const float WalkRate = 1.5f;
    float walkStart, strideSpeed;
    readonly float[] reach = new float[14];
    public float MotionSpeed => strideSpeed * Mathf.Abs(transform.lossyScale.z);
    protected Pose[] MotionFrame(int action, int frame) =>
        walking && clips[0]!=null
            ? clips[0][(int)((Time.time-walkStart)*30f*WalkRate)%clips[0].Length]
            : clips[action][frame-1];

    // BG01 stores only skeleton and hand-held props. CL1 owns meshes and timed effects.
    void LoadMotion(string weapon)
    {
        if (weapon is "Boss_ImmortalEmperor" or "Boss_CursedLibrarian") return;
        var asset=Resources.Load<TextAsset>("BossMotion/"+weapon.Substring(5));
        if (!asset) { Debug.LogError("Missing combat motion for "+weapon,this); return; }
        using var br=new BinaryReader(new MemoryStream(asset.bytes));
        if (new string(br.ReadChars(4))!="BG01" || br.ReadInt32()!=boneCount)
            throw new InvalidDataException(weapon+" skeleton mismatch");
        int[] props=new int[br.ReadInt32()];
        int palm=br.ReadInt32();
        strideSpeed=br.ReadSingle();
        float tip=br.ReadSingle();
        for (int i=0;i<props.Length;i++)
        {
            props[i]=System.Array.IndexOf(labels,br.ReadString());
            if (props[i]<boneCount) throw new InvalidDataException(weapon+" missing prop");
        }
        for (int k=0;k<clips.Length;k++)
        {
            int length=br.ReadInt32(), impact=br.ReadInt32();
            if (k==0) clips[k]=new Pose[length][];
            if (length!=clips[k].Length) throw new InvalidDataException(weapon+" clip "+k);
            var launches=new Vector3[4];
            var bottles=new int[4];
            if (weapon=="Boss_MadAlchemist")
                for (int c=0;c<4;c++) bottles[c]=System.Array.IndexOf(labels,"Phial"+c);
            int launch=k switch {4=>15,5=>18,6=>32,7=>32,9=>12,12=>36,_=>0};
            Vector3 shift=Vector3.zero;
            for (int f=0;f<length;f++)
            {
                if (k==0) clips[k][f]=new Pose[nodes.Length];
                var poses=clips[k][f];
                var old=k==0 ? clips[2][0] : poses;
                var primary=old[props[0]];
                var palettePose=old[props[props.Length-1]];
                for (int i=0;i<boneCount;i++) poses[i]=new Pose(br);
                foreach (int i in props) poses[i]=new Pose(br);
                var held=poses[props[0]];
                if (f+1==impact)
                    reach[k]=(held.position+held.rotation*Vector3.up*tip).z;
                // Use a single release displacement for the entire projectile group.
                // Its influence reaches zero exactly at the authored hit frame.
                if (f+1==launch)
                {
                    float mount=weapon=="Boss_RiddleMaster" ? .62f : tip;
                    shift=held.position+held.rotation*Vector3.up*(mount*held.scale.y)
                        -primary.position-primary.rotation*Vector3.up*mount;
                }
                float fade=launch>0 ? 1-Mathf.InverseLerp(launch,impact,f+1) : 0;
                for (int i=boneCount;i<nodes.Length;i++)
                {
                    var id=labels[i];
                    if (id.StartsWith("Pigment"))
                        poses[i]=Attach(old[i],palettePose,poses[props[1]]);
                    else if (id.StartsWith("Load") || id.StartsWith("Vapor"))
                        poses[i]=Attach(old[i],primary,held);
                    else if (weapon=="Boss_NumberLord" && (id=="Core" || id=="Axis" || id=="Dial" ||
                             id.StartsWith("Bolt") || id.StartsWith("Tail") || id.StartsWith("Sign")))
                    {
                        // NumberLord derives progress from the difference between bolt and core.
                        poses[i]=old[i];
                        poses[i].position+=held.position-primary.position+
                            (held.rotation*Vector3.up-primary.rotation*Vector3.up)*.26f;
                    }
                    else if (launch>0 && f+1>=launch && fade>0 && i!=props[0] &&
                        (weapon switch {
                            "Boss_CursedCaptain" => id=="Anchor" || id.StartsWith("Wave"),
                            "Boss_ArenaKing" => id.StartsWith("Arc"),
                            "Boss_GravityLord" => id!="Well" && !id.StartsWith("Rock"),
                            "Boss_RiddleMaster" => id!="Well" && id!="Lock" && id!="Latch" && !id.StartsWith("Tile"),
                            "Boss_MadPainter" => id!="Palette" && id!="Echo" && id!="Frame",
                            _=>false
                        }))
                        poses[i].position+=shift*fade;
                    else if (id.StartsWith("Phial") || (weapon=="Boss_MadAlchemist" && id.StartsWith("Foam")))
                    {
                        int color=id.StartsWith("Foam") ? id[4]-'0' : id[5]-'0';
                        int start=MadAlchemistSpells.ReleaseFrame(k,color);
                        if (f+1<=start || start==0)
                        {
                            int bottle=bottles[color];
                            launches[color]=poses[palm].position+new Vector3(-.018f,.015f,.034f)-old[bottle].position;
                        }
                        poses[i]=old[i];
                        poses[i].position+=launches[color];
                    }
                }
            }
        }
        bodyRenderer.localBounds=new Bounds(Vector3.up*.55f,Vector3.one*2.6f);
    }

    // The chest joint is inside the armour. Draw the impact flash on the
    // near surface, along the same screen ray. Leave projectile paths intact.
    protected Vector3 FlashPosition(Vector3 goal)
    {
        var camera=Camera.main;
        if (!camera) return goal;
        var center=transform.TransformPoint(goal);
        var toward=camera.orthographic ? -camera.transform.forward
            : (camera.transform.position-center).normalized;
        return transform.InverseTransformPoint(center+toward*(.135f*Mathf.Abs(transform.lossyScale.z)));
    }

    static Pose Attach(Pose effect, Pose before, Pose after)
    {
        if (effect.scale.sqrMagnitude<.000001f) return effect;
        var rotation=after.rotation*Quaternion.Inverse(before.rotation);
        effect.position=after.position+rotation*(effect.position-before.position);
        effect.rotation=rotation*effect.rotation;
        return effect;
    }

    public float MeleeDistance(BattleUnit target, Vector3 direction, bool counter, float fallback)
    {
        if (clips[0]==null) return fallback;
        var boss=GetComponent<BossCombat>();
        int n=boss.Attacks;
        int k=boss.style switch {
            BossCombat.Style.CursedCaptain => boss.Special(target.GetComponent<BattleCombatStats>()) ? 12 : 4+n%4,
            BossCombat.Style.ArenaKing => (n%6) switch { 1=>6, 2=>5, 3=>7, 5=>12, _=>4 },
            BossCombat.Style.MutationKing => n%3==2 ? (boss.Regenerated ? 12 : 7) : 4+n%4,
            BossCombat.Style.MadPainter => n%6==1 ? 5 : 7,
            _ => 0
        };
        if (k==0) return fallback;
        if (counter) k=9;
        // Spit and Bone Armor fire projectiles. Give them room to travel
        // instead of using the reach of the retracted axe.
        if (boss.style==BossCombat.Style.MutationKing && k is 5 or 6)
            return (k==5 ? 1.12f : .91f)*Mathf.Abs(transform.lossyScale.z);
        var chest=BattleFireball.Bone(target,HumanBodyBones.Chest);
        float offset=chest ? Vector3.Dot(chest.position-target.transform.position,direction.normalized) : 0;
        return Mathf.Max(.48f,reach[k])*Mathf.Abs(transform.lossyScale.z)+offset;
    }
}

