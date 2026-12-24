using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(100)]
public sealed class MeadowGrass : MonoBehaviour
{
    [SerializeField] Terrain ground;
    [SerializeField] Material grass;
    [SerializeField] Vector2 xRange = new Vector2(-190, 250);
    [SerializeField, Range(0,4)] float density = 1.8f;
    [SerializeField, Min(0)] float pathHalfWidth = 5.2f;
    [SerializeField] int seed = 127;
    readonly List<(Bounds bounds, Matrix4x4[] transforms)> patches = new();
    readonly Plane[] planes = new Plane[6];
    static readonly int DistanceId = Shader.PropertyToID("_Distance");
    Mesh tuft;
    System.Random rng;
    float RandomBetween(float min, float max) => Mathf.Lerp(min,max,(float)rng.NextDouble());

    void Start()
    {
        if (!ground || !grass || !SystemInfo.supportsInstancing || !grass.enableInstancing)
        {
            Debug.LogWarning("Meadow grass requires terrain and an instancing-enabled material on supported hardware.",this);
            enabled = false;
            return;
        }
        rng = new System.Random(seed);
        tuft = MakeTuft();
        var data = ground.terrainData;
        var origin = ground.transform.position;
        var plants = new List<Vector3>();
        foreach (var tree in data.treeInstances)
        {
            var p = origin + Vector3.Scale(tree.position, data.size);
            if (p.z > 0 && p.z < 65) plants.Add(p);
        }
        var matrices = new List<Matrix4x4>();
        var nearby = new List<Vector3>();
        for (float x = xRange.x; x < xRange.y; x += 10)
        for (int z = -10; z < 60; z += 10)
        {
            nearby.Clear();
            foreach (var plant in plants)
                if (Mathf.Abs(plant.x-x-5)<8 && Mathf.Abs(plant.z-z-5)<8) nearby.Add(plant);
            matrices.Clear();
            Bounds bounds = default;
            for (int i = 0; i < density * 100; i++)
            {
                float px = x + RandomBetween(0,10), pz = z + RandomBetween(0,10);
                if (px > xRange.y || Mathf.Abs(pz) < pathHalfWidth || pz < -7.5f) continue;
                float noise = Mathf.PerlinNoise(50+px*.26f, 20+pz*.32f);
                float chance = Mathf.SmoothStep(.06f,.88f,Mathf.InverseLerp(.25f,.76f,noise));
                foreach (var p in nearby)
                {
                    float dx = p.x-px, dz = p.z-pz;
                    if (dx*dx+dz*dz < 2.8f) { chance = Mathf.Max(chance,.85f); break; }
                }
                if (pz < 0) chance *= .35f;
                else if (pz < 7) chance *= .48f;
                if (RandomBetween(0,1) > chance) continue;
                var point = new Vector3(px,0,pz);
                point.y = ground.SampleHeight(point) + origin.y - .035f;
                float size = RandomBetween(.65f,1.35f);
                if (pz < 0) size *= .47f;
                else if (pz < 7) size *= .72f;
                matrices.Add(Matrix4x4.TRS(point,Quaternion.Euler(0,RandomBetween(0,360),0),Vector3.one*size));
                if (matrices.Count == 1) bounds = new Bounds(point,Vector3.zero);
                else bounds.Encapsulate(point);
            }
            if (matrices.Count == 0) continue;
            bounds.Expand(4f);
            patches.Add((bounds,matrices.ToArray()));
        }
    }

    Mesh MakeTuft()
    {
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        for (int i=0;i<13;i++)
        {
            float angle = i * 2.4f;
            var outwards = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var foot = outwards * RandomBetween(.025f,.34f);
            var side = Vector3.Cross(Vector3.up,outwards)*RandomBetween(.025f,.055f);
            var up = Vector3.up*RandomBetween(.26f,.64f);
            var bend = outwards*RandomBetween(.07f,.25f);
            var mid = foot + up*.55f + bend*.22f;
            float tint = RandomBetween(.68f,1.13f);
            int n = vertices.Count;
            vertices.AddRange(new[]{foot-side,foot+side,mid-side*.65f,mid+side*.65f,foot+up+bend});
            foreach (float h in new[]{0f,0f,.55f,.55f,1f}) uv.Add(new Vector2(h,tint));
            triangles.AddRange(new[]{n,n+2,n+1,n+1,n+2,n+3,n+2,n+4,n+3});
        }
        var mesh = new Mesh { name = "Meadow tuft" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(triangles,0);
        return mesh;
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (!cam || !tuft) return;
        GeometryUtility.CalculateFrustumPlanes(cam,planes);
        float distance = grass.GetFloat(DistanceId);
        var draw = new RenderParams(grass) { camera = cam, shadowCastingMode = ShadowCastingMode.Off };
        foreach (var patch in patches)
        {
            if (patch.bounds.SqrDistance(cam.transform.position) > distance*distance ||
                !GeometryUtility.TestPlanesAABB(planes,patch.bounds)) continue;
            draw.worldBounds = patch.bounds;
            Graphics.RenderMeshInstanced(draw,tuft,0,patch.transforms);
        }
    }

    void OnDestroy() { if (tuft) Destroy(tuft); }
}
