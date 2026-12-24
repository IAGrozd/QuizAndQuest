using UnityEngine;

public sealed class MeadowVariations : MonoBehaviour
{
    [SerializeField] private GameObject[] flowers;
    [SerializeField] private Terrain ground;
    [SerializeField, Range(0, 1)] private float density = .78f;
    [Tooltip("Zero rolls a new meadow on each load. Other values repeat a layout.")]
    [SerializeField] private int seed;
    [SerializeField, Range(0, 1)] private float variation = .85f;
    [SerializeField, Range(0, 1)] private float hillsideDensity = .75f;
    [SerializeField] private GameObject tower;
    [SerializeField] private Vector2[] towerSites;
    private TerrainData original, runtime;
    private TerrainCollider terrainCollider;

    static float Offset(System.Random rng, float range) =>
        ((float)rng.NextDouble() * 2f - 1f) * range;

    void VaryLandscape(System.Random rng)
    {
        original = ground.terrainData;
        var prototypes = original.treePrototypes;
        // Resolve by prefab name so reordering the terrain palette is safe.
        int[] Palette(params string[] names) => System.Array.ConvertAll(names,
            n => System.Array.FindIndex(prototypes, p => p.prefab && p.prefab.name == n));
        var trees = Palette("AppleTree", "Poplar", "Tree_1");
        var bushes = Palette("BerryBush", "MeadowBush");
        var stones = Palette("SlateBoulder", "FlatStone");
        var plants = original.treeInstances;
        var origin = ground.transform.position;
        var size = original.size;
        for (int i = 0; i < plants.Length; i++)
        {
            var a = plants[i];
            bool tree = System.Array.IndexOf(trees, a.prototypeIndex) >= 0;
            var group = tree ? trees : System.Array.IndexOf(bushes, a.prototypeIndex) >= 0 ? bushes : stones;
            if (System.Array.IndexOf(group, a.prototypeIndex) < 0 || rng.NextDouble() >= variation) continue;

            var p = origin + Vector3.Scale(a.position, size);
            // Foreground plants stay short and on the camera side of the verge.
            bool front = p.z < 0;
            if (front && tree) continue;
            p.x += Offset(rng, tree ? 1.25f : .65f);
            p.z = front ? Mathf.Min(-7f, p.z + Offset(rng, .25f))
                        : Mathf.Max(tree ? 10f : 5.5f, p.z + Offset(rng, tree ? 1.5f : .7f));
            int choice = group[rng.Next(group.Length)];
            if (choice >= 0) a.prototypeIndex = choice;
            float scale = 1 + Offset(rng, .14f);
            a.widthScale *= scale;
            a.heightScale = Mathf.Min(a.heightScale * scale, front ? .59f : float.MaxValue);
            a.rotation = (float)rng.NextDouble() * Mathf.PI * 2;
            float u = (p.x - origin.x) / size.x, v = (p.z - origin.z) / size.z;
            float height = original.GetInterpolatedHeight(u, v) - a.widthScale * (tree ? .19f : .12f);
            a.position = new Vector3(u, height / size.y, v);
            plants[i] = a;
        }

        // Never write a generated layout back to the shared terrain asset.
        runtime = Instantiate(original);
        var scenery = new System.Collections.Generic.List<TreeInstance>(plants);
        var blooms = Palette("Daisy", "Tulip", "Bellflower");
        void Place(int type, float x, float z, float scale, float sink)
        {
            if (type < 0) return;
            float u = (x - origin.x) / size.x, v = (z - origin.z) / size.z;
            float y = original.GetInterpolatedHeight(u, v) - sink * scale;
            scenery.Add(new TreeInstance {
                prototypeIndex = type, position = new Vector3(u, y / size.y, v),
                widthScale = scale, heightScale = scale, rotation = (float)rng.NextDouble() * 6.283185f,
                color = Color.white, lightmapColor = Color.white
            });
        }

        // Stagger the two slopes and leave open stretches between small groups.
        for (int row = 0; row < 2; row++)
        for (float center = -190 + row * 9; center < 260; center += 18)
        {
            if (rng.NextDouble() >= hillsideDensity) continue;
            float x = center + Offset(rng, 4), z = 25 + row * 18 + Offset(rng, 5);
            bool shrub = rng.Next(2) == 0;
            float side = rng.Next(2) == 0 ? 1 : -1;
            Place(shrub ? bushes[rng.Next(2)] : stones[rng.Next(2)], x, z,
                1.65f + row * .35f + Offset(rng, .24f), .18f);
            if (rng.Next(3) == 0)
                Place(shrub ? stones[0] : bushes[1], x - side * 2, z + .3f, 1.3f, .16f);
            int flower = blooms[rng.Next(blooms.Length)];
            int count = rng.Next(3, 6);
            for (int j = 0; j < count; j++)
                Place(flower, x + side * (1.2f + j * .62f), z - 1 + Offset(rng, .65f),
                    1.35f + row * .25f + Offset(rng, .22f), .055f);
        }
        runtime.SetTreeInstances(scenery.ToArray(), false);
        ground.terrainData = runtime;
        terrainCollider = ground.GetComponent<TerrainCollider>();
        if (terrainCollider && terrainCollider.terrainData == original) terrainCollider.terrainData = runtime;
    }

    void OnDestroy()
    {
        if (!runtime) return;
        if (ground && ground.terrainData == runtime) ground.terrainData = original;
        if (terrainCollider && terrainCollider.terrainData == runtime) terrainCollider.terrainData = original;
        Destroy(runtime);
    }

    void Start()
    {
        if (!ground || !ground.terrainData) return;
        var rng = new System.Random(seed == 0 ? System.Guid.NewGuid().GetHashCode() : seed);
        if (variation > 0) VaryLandscape(rng);
        if (flowers != null && flowers.Length > 0) PlantFlowers(rng);
        if (!tower || towerSites == null) return;
        foreach (var site in towerSites)
        {
            var p = new Vector3(site.x + Offset(rng, 3), 0, Mathf.Max(35, site.y + Offset(rng, 4)));
            p.y = ground.SampleHeight(p) + ground.transform.position.y;
            var landmark = Instantiate(tower, p, Quaternion.Euler(0, 160 + Offset(rng, 25), 0), transform);
            landmark.transform.localScale = Vector3.one * (.22f + Offset(rng, .02f));
        }
    }

    void PlantFlowers(System.Random rng)
    {
        foreach (Transform bed in transform)
        {
            if (rng.NextDouble() > density) continue;
            var flower = flowers[rng.Next(flowers.Length)];
            if (!flower) continue;
            int count = rng.Next(2, 5);
            for (int i = 0; i < count; i++)
            {
                var p = bed.position + new Vector3((float)rng.NextDouble()*2-1, 0,
                    (float)rng.NextDouble()-.5f);
                p.y = ground.SampleHeight(p) + ground.transform.position.y - .035f;
                var rotation = Quaternion.Euler(0, (float)rng.NextDouble()*360, 0);
                var instance = Instantiate(flower, p, rotation, bed);
                instance.transform.localScale *= (.65f + (float)rng.NextDouble()*.45f);
            }
        }
    }
}

