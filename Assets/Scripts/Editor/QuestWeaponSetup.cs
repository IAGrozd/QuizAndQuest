using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static class QuestWeaponSetup
{
    const string Dir="Assets/Prefabs/Weapons/";
    const string Source="Tools/WeaponSources/";
    static float F(string t)=>float.Parse(t,CultureInfo.InvariantCulture);
    static string[] Parts(string line)=>line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);

    static Mesh Read(string file)
    {
        var colors=new Dictionary<string,Color>();
        string key="";
        foreach(var line in File.ReadLines(Path.ChangeExtension(file,"mtl")))
        {
            var a=Parts(line);
            if(a.Length==0) continue;
            if(a[0]=="newmtl") key=a[1];
            if(a[0]=="Kd") colors[key]=new Color(F(a[1]),F(a[2]),F(a[3]),key=="glow"||key=="flame"||key=="poison"?1:0);
            if(a[0]=="Ke" && F(a[1])+F(a[2])+F(a[3])>0) {
                var c=colors[key]; c.a=1; colors[key]=c;
            }
        }
        var vertices=new List<Vector3>();
        var output=new List<Vector3>();
        var tint=new List<Color>();
        var indices=new List<int>();
        foreach(var line in File.ReadLines(file))
        {
            var a=Parts(line);
            if(a.Length==0) continue;
            if(a[0]=="v") vertices.Add(new Vector3(F(a[1]),F(a[2]),F(a[3])));
            if(a[0]=="usemtl") key=a[1];
            if(a[0]!="f") continue;
            int first=output.Count;
            for(int i=1;i<a.Length;i++)
            {
                int id=int.Parse(a[i].Split('/')[0]);
                output.Add(vertices[id<0?vertices.Count+id:id-1]);
                tint.Add(colors[key]);
                if(i>2) { indices.Add(first);indices.Add(first+i-2);indices.Add(first+i-1); }
            }
        }
        var mesh=new Mesh{name=Path.GetFileNameWithoutExtension(file)};
        if(output.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(output);mesh.SetColors(tint);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
        return mesh;
    }

    [MenuItem("Tools/Quiz/Build weapon assets")]
    public static void Build()
    {
        var path="Assets/Materials/Weapons/Facets.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){
            mat=new Material(Shader.Find("Quiz/Weapon Facets"));
            AssetDatabase.CreateAsset(mat,path);
        }
        var sandbox=EditorSceneManager.NewPreviewScene();
        try {
            foreach(var file in Directory.GetFiles(Source,"*.obj"))
            {
                var mesh=Read(file);
                var target="Assets/Models/Weapons/"+mesh.name+".asset";
                var old=AssetDatabase.LoadAssetAtPath<Mesh>(target);
                if(old) {EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);mesh=old;}
                else AssetDatabase.CreateAsset(mesh,target);
                var prefab=Dir+mesh.name+".prefab";
                if(File.Exists(prefab))continue;
                var go=EditorUtility.CreateGameObjectWithHideFlags(mesh.name,HideFlags.None,typeof(MeshFilter),typeof(MeshRenderer));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,sandbox);
                go.GetComponent<MeshFilter>().sharedMesh=mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial=mat;
                PrefabUtility.SaveAsPrefabAsset(go,prefab);
            }
            AssetDatabase.SaveAssets();
        } finally {EditorSceneManager.ClosePreviewScene(sandbox);}
    }

    static string Right(Animator a,string name)
    {
        if(name.StartsWith("Boss_"))return name;
        switch(name) {
            case "KingWorrier":return "Boss_ArenaKing";
            case "Hero_Knight":return "Hero_Sword";
            case "Hero_Tank":return "Tank_Shield";
            case "Hero_Assassin":return "Assassin_Dagger";
            case "Hero_Mage":return "Mage_Staff";
            case "Hero_Druid":return "Druid_Staff";
            case "Hero_Zombe":return "Undead_Scythe";
            case "Hero_Healer":return "Healer_Mace";
        }
        switch(a.runtimeAnimatorController.name) {
            case "AC_Enemy_Bandit":return "Bandit_Sword";
            case "AC_Enemy_Berserker":return "Berserker_Axe";
            case "AC_Enemy_Brute":return "Brute_Club";
            case "AC_Enemy_Trickster":return "Trickster_Dagger";
            case "AC_Enemy_Sorcerer":return "Sorcerer_Staff";
            case "AC_Enemy_Shaman":return "Shaman_Staff";
            default: throw new Exception(name);
        }
    }

    static float Size(string id)
    {
        if(id.EndsWith("Dagger"))return .26f;
        if(id.EndsWith("Staff"))return .78f;
        switch(id){
            case "Tank_Shield":return .39f;
            case "Tank_Hammer":return .45f;
            case "Hero_Sword":return .62f;
            case "Boss_CursedLibrarian":return .31f;
            case "Boss_ImmortalEmperor":return .93f;
            case "Boss_RiddleMaster":case "Boss_GravityLord":case "Boss_MadPainter":return .78f;
            case "Undead_Scythe":return .79f;
            case "Healer_Mace":return .42f;
            case "Berserker_Axe":return .63f;
            default:return .54f;
        }
    }

    static Transform Bone(GameObject root,string suffix)=>root.GetComponentsInChildren<Transform>(true).First(t=>t.name.EndsWith(":"+suffix));
    static IEnumerable<string> Paths()=>new[]{"Heroes","Enemies","Bosses"}.SelectMany(n=>Directory.GetFiles("Assets/Prefabs/"+n,"*.prefab",SearchOption.AllDirectories)).Select(p=>p.Replace('\\','/')).OrderBy(p=>p).Where(p=>AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponentInChildren<Animator>(true));

    static void Equip(GameObject root,string id,bool left)
    {
        string side=left?"Left":"Right";
        var hand=Bone(root,side+"Hand");
        
        
        var fingers=hand.Cast<Transform>().Where(t=>t.name.EndsWith("1")&&!t.name.Contains("Thumb")).ToArray();
        var knuckle=fingers.Aggregate(Vector3.zero,(v,t)=>v+t.position)/fingers.Length;
        
        var r=root.transform.right*(left?-1:1);
        var up=root.transform.up;
        float height=Vector3.Dot(Bone(root,"Head").position-Bone(root,"Hips").position,up)*3.65f;
        if(height<=0)throw new Exception(root.name);
        // Refine the bone estimate against the visible palm in the prefab pose.
        var grip=Vector3.Lerp(hand.position,knuckle,.72f);
        var center=Vector3.zero;
        float weight=0;
        var baked=new Mesh();
        try {
            foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(!skin.bones.Contains(hand)) continue;
                skin.BakeMesh(baked);
                foreach(var local in baked.vertices)
                {
                    var v=skin.transform.TransformPoint(local);
                    float k=1-(v-grip).sqrMagnitude/(height*height*.0016f);
                    if(k<=0)continue;
                    center+=v*k; weight+=k;
                }
            }
        } finally {Object.DestroyImmediate(baked);}
        if(weight>0)grip=Vector3.Lerp(grip,center/weight,.9f);
        grip-=r*height*.004f;
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+id+".prefab");
        float length=prefab.GetComponent<MeshFilter>().sharedMesh.bounds.size.y;
        Transform t=hand.Find(id);
        if(!t)t=((GameObject)PrefabUtility.InstantiatePrefab(prefab,hand)).transform;
        t.localScale=Vector3.one*((id=="Tank_Shield"?.72f:.64f)*Size(id)*height/length/hand.lossyScale.x);
        t.position=grip;
        // Solve in a sampled pose without writing animation keys to the source skeleton.
        var sample=Object.Instantiate(root,root.transform);
        try {
            sample.transform.SetParent(null,false);
            sample.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            Clip(sample,"idle").SampleAnimation(sample,Clip(sample,"idle").length*.42f);
            var posed=Bone(sample,side+"Hand");
            var axis=new Vector3(left?-.08f:.08f,.42f,1).normalized;
            var normal=new Vector3(.94f,.32f,-.2f);
            if(id.EndsWith("Staff") || id=="Boss_RiddleMaster" || id=="Boss_GravityLord" || id=="Boss_ImmortalEmperor" || id=="Boss_MadPainter"||id=="Undead_Scythe")
                axis=new Vector3(.05f,.64f,.95f).normalized;
            if(id=="Tank_Shield"||id=="Boss_CursedLibrarian")
            {
                axis=Vector3.up;
                normal=new Vector3(left?-.64f:.75f,0,1).normalized;
                t.localPosition+=posed.InverseTransformVector(normal*height*.012f);
            }
            if(id=="Undead_Scythe")
            {
                // Keep the blade clear of the face in the sampled idle pose.
                axis=new Vector3(.38f,.76f,.67f).normalized;
                normal=new Vector3(1,0,-.8f);
            }
            t.localRotation=Quaternion.Inverse(posed.rotation)*Quaternion.LookRotation(Vector3.ProjectOnPlane(normal,axis),axis);
        } finally {Object.DestroyImmediate(sample);}
        t.gameObject.layer=root.layer;
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
    }

    public static string Attach() => AttachMatching(null);
    public static string AttachMatching(string[] names)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null)throw new Exception("Leave play/prefab mode first.");
        int n=0;
        foreach(var path in Paths().ToArray())
        {
            if(names!=null && !names.Contains(Path.GetFileNameWithoutExtension(path))) continue;
            var root=PrefabUtility.LoadPrefabContents(path);
            try {
                var a=root.GetComponentInChildren<Animator>(true);
                bool tank=root.name=="Hero_Tank";
                if(tank)Equip(root,"Tank_Hammer",false);
                Equip(root,Right(a,root.name),tank);
                if(root.name=="Hero_Assassin")Equip(root,"Assassin_Dagger",true);
                PrefabUtility.SaveAsPrefabAsset(root,path,out bool ok);
                if(!ok)throw new Exception(path);
                n++;
            } finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        return n+" characters";
    }
    static AnimationClip Clip(GameObject root,string state)
    {
        var a=root.GetComponentInChildren<Animator>(true);
        var ctrl=a.runtimeAnimatorController??AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Controllers/Enemies/AC_Enemy_Bandit.controller");
        return ctrl.animationClips.First(c=>c.name.ToLower().Contains(state)||(state=="idle"?c.name.Contains("Breathing"):c.name.Contains("Punch")));
    }
    public static string Preview(string state)
    {
        var scene=EditorSceneManager.NewPreviewScene();
        int w=320;
        var sheet=new Texture2D(7*w,7*w,TextureFormat.RGB24,false);
        var rt=new RenderTexture(w,w,24);
        var prev=RenderTexture.active;
        var report=new List<string>();
        try {
            var cam=new GameObject("Preview").AddComponent<Camera>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cam.gameObject,scene);
            cam.scene=scene; cam.orthographic=true; cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.32f,.39f,.48f);cam.targetTexture=rt;
            var sun=new GameObject("Light").AddComponent<Light>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sun.gameObject,scene);
            sun.type=LightType.Directional;sun.intensity=1.5f;sun.transform.rotation=Quaternion.Euler(35,145,0);
            int i=0;
            foreach(var path in Paths()){
                var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),scene);
                root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var a=root.GetComponentInChildren<Animator>(true);
                var hand=Bone(root,root.name=="Hero_Tank"?"LeftHand":"RightHand");
                var weapon=hand.Find(Right(a,root.name));
                if(!weapon)throw new Exception(root.name);
                var h=Bone(root,"Head").position.y*1.27f;
                var clip=Clip(root,state);
                if(clip!=null)clip.SampleAnimation(root,clip.length*.42f);
                var focus=Bone(root,"Hips").position+Vector3.up*h*.05f;
                focus += Vector3.forward*h*(state=="attack"?.37f:.16f);
                cam.orthographicSize=h*(state=="attack"?1.08f:.73f);
                cam.transform.position=focus+new Vector3(1,.14f,.38f)*h*3;
                cam.transform.LookAt(focus);
                cam.Render();RenderTexture.active=rt;
                sheet.ReadPixels(new Rect(0,0,w,w),i%7*w,(6-i/7)*w);
                report.Add(i+" "+root.name+" "+weapon.name+" "+(clip?clip.name:"none")+" "+weapon.up+" "+h);
                i++;
                Object.DestroyImmediate(root);
            }
            File.WriteAllLines("Temp/Weapons"+state+".txt",report);
            File.WriteAllBytes("Temp/Weapons"+state+".png",sheet.EncodeToPNG());
            return i+" rendered";
        } finally {RenderTexture.active=prev; EditorSceneManager.ClosePreviewScene(scene);Object.DestroyImmediate(rt);Object.DestroyImmediate(sheet);}
    }
}
