
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

// Draws green outlines around enemies and allied ability targets.
// BattleTargetSelector remains responsible for target selection.
public class BattleEnemyOutlineHighlighter : MonoBehaviour
{
    [Header("Outline")]
    [SerializeField] private Material outlineMaterial;
    [SerializeField, Min(0.1f)] private float hoverRayDistance = 250f;
    [SerializeField] private LayerMask raycastLayers = ~0;

    private readonly Dictionary<BattleUnit, List<Renderer>> outlines =
        new Dictionary<BattleUnit, List<Renderer>>();

    private readonly Dictionary<BattleUnit, List<Renderer>> allyOutlines =
        new Dictionary<BattleUnit, List<Renderer>>();

    private readonly HashSet<BattleUnit> selected = new HashSet<BattleUnit>();

    private bool allyTargetMode;
    private BattleUnit hovered;
    private bool hoverEnabled = true;
    private bool itemTargeting;

    public void BeginItemTargeting(List<BattleUnit> candidates, bool allies)
    {
        if (allies) BeginAllyTargeting(candidates);
        else ClearSelectedTargets();
        itemTargeting = true;
        SetHoverEnabled(true);
    }

    public void EndItemTargeting()
    {
        itemTargeting = false;
        if (allyTargetMode) EndAllyTargeting();
        else ClearSelectedTargets();
    }

    public BattleUnit HoveredEnemy { get; private set; }

    public void SetHoverEnabled(bool enabled)
    {
        hoverEnabled = enabled;

        if (!enabled)
        {
            hovered = null;
            HoveredEnemy = null;
        }

        Refresh();
    }

    public void RegisterEnemies(IEnumerable<BattleUnit> units)
    {
        ClearAll();

        if (outlineMaterial == null)
        {
            Debug.LogWarning(
                "BattleEnemyOutlineHighlighter: Assign the outline material in Inspector.",
                this);
            return;
        }

        foreach (BattleUnit unit in units)
        {
            if (unit == null || unit.Team != BattleUnit.Side.Enemy)
                continue;

            var shells = new List<Renderer>();

            bool sampledCaster = unit.TryGetComponent<SampledBossSpells>(out _);
            foreach (Renderer source in unit.GetComponentsInChildren<Renderer>(true))
            {
                if (sampledCaster && source is not SkinnedMeshRenderer) continue;
                if (source.gameObject.name.StartsWith("__EnemyOutline_"))
                    continue;

                if (source is SkinnedMeshRenderer skinned &&
                    skinned.sharedMesh != null)
                {
                    shells.Add(CreateSkinnedOutline(skinned));
                }
                else if (source is MeshRenderer meshRenderer &&
                         meshRenderer.TryGetComponent(out MeshFilter meshFilter) &&
                         meshFilter.sharedMesh != null)
                {
                    shells.Add(CreateMeshOutline(meshRenderer, meshFilter));
                }
            }

            outlines.Add(unit, shells);
            SetVisible(unit, false);
        }
    }

    // Used for abilities targeting teammates: Transform, Heal, Shield.
    public void BeginAllyTargeting(IEnumerable<BattleUnit> candidates)
    {
        EndAllyTargeting();

        allyTargetMode = true;
        hovered = null;
        HoveredEnemy = null;
        selected.Clear();

        if (outlineMaterial == null)
        {
            Debug.LogWarning(
                "BattleEnemyOutlineHighlighter: Assign the outline material in Inspector.",
                this);
            return;
        }

        if (candidates != null)
        {
            foreach (BattleUnit unit in candidates)
            {
                if (unit == null ||
                    !unit.IsAlive ||
                    unit.Team != BattleUnit.Side.Hero ||
                    allyOutlines.ContainsKey(unit))
                    continue;

                var shells = new List<Renderer>();

                foreach (Renderer source in unit.GetComponentsInChildren<Renderer>(true))
                {
                    if (!source.enabled ||
                        source.gameObject.name.StartsWith("__EnemyOutline_") ||
                        source.gameObject.name.StartsWith("__AllyOutline_"))
                        continue;

                    if (source is SkinnedMeshRenderer skinned &&
                        skinned.sharedMesh != null)
                    {
                        shells.Add(CreateSkinnedOutline(
                            skinned, "__AllyOutline_Skinned"));
                    }
                    else if (source is MeshRenderer meshRenderer &&
                             meshRenderer.TryGetComponent(out MeshFilter meshFilter) &&
                             meshFilter.sharedMesh != null)
                    {
                        shells.Add(CreateMeshOutline(
                            meshRenderer, meshFilter, "__AllyOutline_Mesh"));
                    }
                }

                allyOutlines.Add(unit, shells);
                SetVisible(unit, false);
            }
        }

        Refresh();
    }

    public void EndAllyTargeting()
    {
        allyTargetMode = false;
        hovered = null;
        HoveredEnemy = null;
        selected.Clear();

        foreach (var pair in allyOutlines)
        {
            foreach (Renderer renderer in pair.Value)
            {
                if (renderer != null)
                    Destroy(renderer.gameObject);
            }
        }

        allyOutlines.Clear();
        Refresh();
    }

    public void SetSelectedTargets(IEnumerable<BattleUnit> targets)
    {
        selected.Clear();

        if (targets != null)
        {
            foreach (BattleUnit unit in targets)
            {
                if (unit != null &&
                    unit.IsAlive &&
                    (allyTargetMode
                        ? allyOutlines.ContainsKey(unit)
                        : outlines.ContainsKey(unit)))
                {
                    selected.Add(unit);
                }
            }
        }

        Refresh();
    }

    public void ClearSelectedTargets()
    {
        selected.Clear();
        Refresh();
    }

    private void Update()
    {
        BattleUnit next = hoverEnabled && !BattlePause.BlockInput ? GetHoveredUnit() : null;

        if (next != hovered)
        {
            hovered = next;
            Refresh();
        }

        HoveredEnemy = !allyTargetMode &&
                       hovered != null &&
                       hovered.Team == BattleUnit.Side.Enemy &&
                       hovered.IsAlive
            ? hovered
            : null;

        if (selected.RemoveWhere(unit => unit == null || !unit.IsAlive) > 0)
            Refresh();

        if (hovered != null && !hovered.IsAlive)
        {
            hovered = null;
            HoveredEnemy = null;
            Refresh();
        }
    }

    private BattleUnit GetHoveredUnit()
    {
        if ((allyTargetMode ? allyOutlines.Count : outlines.Count) == 0 ||
            Camera.main == null)
            return null;

        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
            return null;

        return UnitAt(Input.mousePosition);
    }

    public BattleUnit UnitAt(Vector3 screenPosition)
    {
        if (!Camera.main) return null;
        Ray ray = Camera.main.ScreenPointToRay(screenPosition);

        RaycastHit[] hits = Physics.RaycastAll(
            ray,
            hoverRayDistance,
            raycastLayers,
            QueryTriggerInteraction.Collide);

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            BattleUnit unit = hit.collider.GetComponentInParent<BattleUnit>();
            // An excluded character in front must not select someone behind it.
            if (itemTargeting && unit != null)
                return unit.IsAlive && (allyTargetMode ? allyOutlines.ContainsKey(unit) : outlines.ContainsKey(unit))
                    ? unit : null;

            if (unit != null &&
                unit.IsAlive &&
                (allyTargetMode
                    ? allyOutlines.ContainsKey(unit)
                    : (unit.Team == BattleUnit.Side.Enemy &&
                       outlines.ContainsKey(unit))))
            {
                return unit;
            }
        }

        return null;
    }

    private void Refresh()
    {
        foreach (var pair in outlines)
        {
            BattleUnit unit = pair.Key;

            SetVisible(
                unit,
                !allyTargetMode &&
                unit != null &&
                unit.IsAlive &&
                (unit == hovered || selected.Contains(unit)));
        }

        foreach (var pair in allyOutlines)
        {
            BattleUnit unit = pair.Key;

            SetVisible(
                unit,
                allyTargetMode &&
                unit != null &&
                unit.IsAlive &&
                (unit == hovered || selected.Contains(unit)));
        }
    }

    private void SetVisible(BattleUnit unit, bool value)
    {
        List<Renderer> meshes;

        if (!outlines.TryGetValue(unit, out meshes) &&
            !allyOutlines.TryGetValue(unit, out meshes))
            return;

        foreach (Renderer renderer in meshes)
        {
            if (renderer != null)
                renderer.enabled = value;
        }
    }

    private SkinnedMeshRenderer CreateSkinnedOutline(
        SkinnedMeshRenderer original,
        string shellName = "__EnemyOutline_Skinned")
    {
        GameObject shell = new GameObject(shellName);
        shell.layer = 2; // Ignore Raycast
        shell.transform.SetParent(original.transform, false);

        var copy = shell.AddComponent<SkinnedMeshRenderer>();

        copy.sharedMesh = original.sharedMesh;
        copy.bones = original.bones;
        copy.rootBone = original.rootBone;
        copy.localBounds = original.localBounds;
        copy.updateWhenOffscreen = true;
        copy.quality = original.quality;

        AssignMaterials(copy, original.sharedMesh.subMeshCount);
        ConfigureRenderer(copy);

        return copy;
    }

    private MeshRenderer CreateMeshOutline(
        MeshRenderer original,
        MeshFilter filter,
        string shellName = "__EnemyOutline_Mesh")
    {
        GameObject shell = new GameObject(shellName);
        shell.layer = 2; // Ignore Raycast
        shell.transform.SetParent(original.transform, false);

        shell.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;

        var copy = shell.AddComponent<MeshRenderer>();

        AssignMaterials(copy, filter.sharedMesh.subMeshCount);
        ConfigureRenderer(copy);

        return copy;
    }

    private void AssignMaterials(Renderer renderer, int count)
    {
        Material[] materials = new Material[Mathf.Max(1, count)];

        for (int i = 0; i < materials.Length; i++)
            materials[i] = outlineMaterial;

        renderer.sharedMaterials = materials;
    }

    private static void ConfigureRenderer(Renderer renderer)
    {
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.enabled = false;
    }

    public void ClearAll()
    {
        itemTargeting = false;
        EndAllyTargeting();

        hovered = null;
        HoveredEnemy = null;
        hoverEnabled = true;
        selected.Clear();

        foreach (var pair in outlines)
        {
            foreach (Renderer renderer in pair.Value)
            {
                if (renderer != null)
                    Destroy(renderer.gameObject);
            }
        }

        outlines.Clear();
    }

    private void OnDisable() => ClearAll();

    private void OnDestroy() => ClearAll();
}
