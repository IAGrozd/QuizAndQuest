using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Sampled boss rigs share Blender's 30 fps mesh and pose format.
public abstract partial class SampledBossSpells : MonoBehaviour
{
    public abstract void React(BattleCharacterAnimator.Motion motion);
    public abstract IEnumerator Cast(BattleUnit target, int attacks, bool defended, bool counter=false);
    public abstract IEnumerator Recover();
    protected int boneCount;
    protected struct Pose
    {
        public Vector3 position, scale;
        public Quaternion rotation;
        public Pose(BinaryReader br)
        {
            position = ReadVector(br);
            rotation = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            scale = ReadVector(br);
        }
        public void Apply(Transform t)
        {
            t.SetLocalPositionAndRotation(position, rotation);
            t.localScale = scale;
        }
    }

    static Vector3 ReadVector(BinaryReader br) => new(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
    readonly Dictionary<string, Material> palette = new();
    readonly List<Mesh> meshes = new();
    protected readonly Pose[][][] clips = new Pose[14][][];
    AnimationClip sharedDeath;
    readonly List<MeshRenderer> originalWeapons = new();
    bool showingAnimator;
    internal bool ShowingAnimator => showingAnimator;
    BattleCharacterAnimator battleAnimator;
    public float DefeatDuration => sharedDeath ? sharedDeath.length + .08f
        : (clips[clips.Length - 1]?.Length ?? 0) / 30f;
    protected Transform[] nodes;
    protected string[] labels;
    SkinnedMeshRenderer bodyRenderer;
    internal SkinnedMeshRenderer BodyRenderer => bodyRenderer;
    Mesh walkMesh, castMesh;
    Transform[] walkBones, castBones;
    Transform walkRoot;
    Bounds walkBounds;
    protected bool walking;
    protected Transform hand;
    Transform Child(string label)
    {
        var t = new GameObject(label).transform;
        t.gameObject.layer = gameObject.layer;
        t.SetParent(transform, false);
        return t;
    }

    protected void LoadRig(BinaryReader br, SkinnedMeshRenderer source, string weapon)
    {
        if (br.ReadString() != "CL1") throw new InvalidDataException("Unknown librarian format");
        boneCount = br.ReadInt32();
        var bind = new Matrix4x4[boneCount];
        var bones = new Transform[boneCount];
        for (int i=0; i<boneCount; i++)
        {
            var p = new Pose(br);
            bind[i] = Matrix4x4.TRS(p.position,p.rotation,p.scale).inverse;
            bones[i] = Child("Pose_" + i);
        }
        nodes = new Transform[boneCount + br.ReadInt32()];
        labels = new string[nodes.Length];
        bones.CopyTo(nodes, 0);
        foreach (var old in GetComponentsInChildren<MeshRenderer>(true))
            if (old.name == weapon)
            {
                if (old.enabled) originalWeapons.Add(old);
                old.enabled = false;
            }
        var skin = source.sharedMaterial;
        for (int i=boneCount-1; i<nodes.Length; i++)
        {
            string label = br.ReadString();
            bool body = i < boneCount;
            var t = body ? null : nodes[i] = Child(label);
            if (!body) labels[i]=label;
            int count = br.ReadInt32();
            if (count == 0)
            {
                var lamp = t.gameObject.AddComponent<Light>();
                lamp.color = label == "Radiance0" ? new Color(.53f,.12f,1) : new Color(.1f,1,.65f);
                lamp.range = transform.lossyScale.y * .56f;
                continue;
            }
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var uv = body ? new Vector2[count] : null;
            var weights = body ? new BoneWeight[count] : null;
            for (int j=0; j<count; j++)
            {
                vertices[j] = ReadVector(br);
                normals[j] = ReadVector(br);
                if (!body) continue;
                uv[j] = new Vector2(br.ReadSingle(),br.ReadSingle());
                weights[j] = new BoneWeight {
                    boneIndex0=br.ReadInt32(), weight0=br.ReadSingle(),
                    boneIndex1=br.ReadInt32(), weight1=br.ReadSingle(),
                    boneIndex2=br.ReadInt32(), weight2=br.ReadSingle(),
                    boneIndex3=br.ReadInt32(), weight3=br.ReadSingle()
                };
            }
            var mesh = new Mesh { name=label, vertices=vertices, normals=normals, subMeshCount=br.ReadInt32() };
            meshes.Add(mesh);
            var mats = new Material[mesh.subMeshCount];
            for (int j=0; j<mats.Length; j++)
            {
                string key = br.ReadString();
                var rgb = ReadVector(br);
                var triangles = new int[br.ReadInt32()];
                for (int k=0;k<triangles.Length;k++) triangles[k]=br.ReadInt32();
                mesh.SetTriangles(triangles,j);
                if (body) { mats[j]=skin; continue; }
                if (!palette.TryGetValue(key,out var mat))
                {
                    var color = new Color(rgb.x,rgb.y,rgb.z);
                    mat = new Material(skin.shader) { name=key, color=color.gamma };
                    mat.SetFloat("_Cull",0);
                    if (key is "Honey light" or "Soul light" or "Arcane" or "Curse" or "glow"
                        or "Caustic" or "Glacier" or "Ember" or "Marrow" or "Magenta" or "Turquoise")
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor",color*2.5f);
                    }
                    palette.Add(key,mat);
                }
                mats[j]=mat;
            }
            if (body)
            {
                mesh.uv=uv;
                mesh.bindposes=bind;
                mesh.boneWeights=weights;
                mesh.RecalculateTangents();
                bodyRenderer=source;
                walkMesh=source.sharedMesh;
                walkBones=source.bones;
                walkRoot=source.rootBone;
                walkBounds=source.localBounds;
                castMesh=mesh;
                castBones=bones;
                SetWalking(false);
            }
            else
            {
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=mats;
            }
        }
        for (int i=1;i<clips.Length;i++)
        {
            br.ReadString();
            var frames = clips[i] = new Pose[br.ReadInt32()][];
            for (int f=0;f<frames.Length;f++)
            {
                var poses = frames[f] = new Pose[nodes.Length];
                for (int j=0;j<nodes.Length;j++)
                    if (j<boneCount || br.ReadBoolean()) poses[j]=new Pose(br);
            }
        }
        LoadMotion(weapon);
        battleAnimator=GetComponent<BattleCharacterAnimator>();
        if (clips[0]!=null && GetComponentInChildren<Animator>() is Animator rig &&
            rig.runtimeAnimatorController)
            sharedDeath=System.Array.Find(rig.runtimeAnimatorController.animationClips,
                clip=>clip && clip.name=="HumanM@Death01");
    }

    // Dodge and Victory live only on the Animator. Keep sampled spell poses
    // from overwriting them, and preserve the two bespoke defeat clips.
    protected bool UseAnimatorPose(bool defeated)
    {
        bool useAnimator=defeated ? sharedDeath!=null : battleAnimator &&
            battleAnimator.Current is BattleCharacterAnimator.Motion.Dodge or BattleCharacterAnimator.Motion.Victory;
        if (showingAnimator==useAnimator) return useAnimator;
        showingAnimator=useAnimator;
        UseOriginalRig(useAnimator || (walking && clips[0]==null));
        foreach (var weapon in originalWeapons)
            if (weapon) weapon.enabled=useAnimator;
        if (useAnimator)
            for (int i=boneCount;i<nodes.Length;i++) nodes[i].gameObject.SetActive(false);
        return useAnimator;
    }

    // The Blender actions are stationary. Preserve the existing locomotion rig.
    protected void SetWalking(bool moving)
    {
        walking=moving;
        if (clips[0]!=null)
        {
            if (moving) walkStart=Time.time;
            return;
        }
        if (moving)
        {
            var rig=GetComponentInChildren<Animator>();
            if (rig && rig.isHuman && rig.isInitialized)
                hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
            if (!hand) hand=System.Array.Find(walkBones,b=>b && b.name.EndsWith("RightHand"));
        }
        UseOriginalRig(moving);
    }

    void UseOriginalRig(bool moving)
    {
        bodyRenderer.sharedMesh=moving ? walkMesh : castMesh;
        bodyRenderer.bones=moving ? walkBones : castBones;
        bodyRenderer.rootBone=moving ? walkRoot : transform;
        bodyRenderer.localBounds=moving ? walkBounds : clips[0]!=null
            ? new Bounds(Vector3.up*.55f,Vector3.one*2.6f)
            : new Bounds(Vector3.up*.52f,Vector3.one*1.35f);
    }

    protected void OnDestroy()
    {
        foreach (var m in meshes) Destroy(m);
        foreach (var m in palette.Values) Destroy(m);
    }

}
