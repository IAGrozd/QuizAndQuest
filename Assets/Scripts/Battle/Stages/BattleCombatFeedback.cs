using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Visual only. Does not change HP, turn order, animation states or selection.
// Attached automatically by BattleCombatStats.Configure()/TakeDamage().
public class BattleCombatFeedback : MonoBehaviour
{
    [Header("Damage / Heal Flash")]
    [SerializeField, Min(0.01f)] private float flashDuration = 0.16f;
    [SerializeField, Range(0f, 1f)] private float flashStrength = 0.9f;
    [SerializeField] private Color damageFlashColor = new Color(1f, 0.1f, 0.12f, 1f);
    [SerializeField] private Color healFlashColor = new Color(0.25f, 1f, 0.45f, 1f);

    [Header("Floating Numbers")]
    [SerializeField, Min(0.1f)] private float numberDuration = 0.95f;
    [SerializeField, Min(0f)] private float numberRisePixels = 70f;
    [SerializeField, Min(0f)] private float headOffset = 0.35f;
    [SerializeField] private Color fullDamageColor = new Color(1f, 0.22f, 0.29f, 1f);
    [SerializeField] private Color reducedDamageColor = new Color(1f, 0.82f, 0.20f, 1f);
    [SerializeField] private Color healingColor = new Color(0.28f, 1f, 0.50f, 1f);

    private sealed class FlashPart
    {
        public Renderer renderer;
        public int slot;
        public MaterialPropertyBlock original;
        public MaterialPropertyBlock working;
        public Color baseColor;
        public Color oldColor;
        public bool hasBase;
        public bool hasOld;
    }

    private readonly List<FlashPart> parts = new List<FlashPart>();
    private Coroutine flashRoutine;
    private static Canvas overlay;
    private static BattleCombatFeedback floatingNumberHost;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake() => CacheRenderers();

    private void CacheRenderers()
    {
        parts.Clear();
        bool sampledCaster = TryGetComponent<SampledBossSpells>(out _);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (sampledCaster && r is not SkinnedMeshRenderer) continue;
            if (r == null || r.gameObject.name.StartsWith("__EnemyOutline_")) continue;
            Material[] materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material mat = materials[i];
                if (mat == null) continue;
                bool hasBase = mat.HasProperty(BaseColorId);
                bool hasOld = mat.HasProperty(ColorId);
                if (!hasBase && !hasOld) continue;
                var original = new MaterialPropertyBlock();
                r.GetPropertyBlock(original, i);
                parts.Add(new FlashPart
                {
                    renderer = r,
                    slot = i,
                    original = original,
                    working = new MaterialPropertyBlock(),
                    hasBase = hasBase,
                    hasOld = hasOld,
                    baseColor = hasBase ? mat.GetColor(BaseColorId) : Color.white,
                    oldColor = hasOld ? mat.GetColor(ColorId) : Color.white
                });
            }
        }
    }

    public void ShowDamage(int actualDamage, bool reduced)
    {
        if (actualDamage <= 0) return;
        GameSounds.Play(reduced ? GameSounds.Bank?.Glance : GameSounds.Bank?.Hit);
        Flash(damageFlashColor);
        SpawnNumber("-" + actualDamage, reduced ? reducedDamageColor : fullDamageColor);
    }

    // Visual feedback for a successful Dodge, independent of HP damage.
    // Uses the same floating-number animation and works for both heroes and enemies.
    public void ShowDodge()
    {
        GameSounds.Play(GameSounds.Bank?.Dodge);
        SpawnNumber("DODGE", Color.yellow, 55f);
    }

    // Shown above the actual damage popup on the unit receiving the counterattack.
    // Visual only: damage calculations and counterattack rules stay unchanged.
    public void ShowBossEffect(string text) => SpawnNumber(text, new Color(1f, .83f, .32f), 95f);

    public void ShowCounterAttack()
    {
        SpawnNumber("COUNTER ATTACK", new Color(0.25f, 0.70f, 1f, 1f), 65f);
    }

    public void ShowHeal(int actualHealing)
    {
        if (actualHealing <= 0) return;
        GameSounds.Play(GameSounds.Bank?.Heal);
        Flash(healFlashColor);
        SpawnNumber("+" + actualHealing, healingColor);
    }

    private void Flash(Color color)
    {
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            RestoreColors();
        }
        flashRoutine = StartCoroutine(FlashRoutine(color));
    }

    private IEnumerator FlashRoutine(Color color)
    {
        float elapsed = 0f;
        while (elapsed < flashDuration)
        {
            float p = elapsed / Mathf.Max(0.01f, flashDuration);
            // Fast rise, gradual fade.
            float weight = flashStrength * (p < 0.18f ? 1f : 1f - (p - 0.18f) / 0.82f);
            foreach (FlashPart part in parts)
            {
                if (part.renderer == null) continue;
                part.working.Clear();
                // Preserve original per-renderer overrides as well as material settings.
                part.renderer.GetPropertyBlock(part.working, part.slot);
                if (part.hasBase)
                {
                    Color c = Color.Lerp(part.baseColor, color, weight);
                    c.a = part.baseColor.a;
                    part.working.SetColor(BaseColorId, c);
                }
                if (part.hasOld)
                {
                    Color c = Color.Lerp(part.oldColor, color, weight);
                    c.a = part.oldColor.a;
                    part.working.SetColor(ColorId, c);
                }
                part.renderer.SetPropertyBlock(part.working, part.slot);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        RestoreColors();
        flashRoutine = null;
    }

    private void RestoreColors()
    {
        foreach (FlashPart part in parts)
            if (part.renderer != null) part.renderer.SetPropertyBlock(part.original, part.slot);
    }

    private static Canvas GetOverlay()
    {
        if (overlay != null)
        {
            if (floatingNumberHost == null) floatingNumberHost = overlay.GetComponent<BattleCombatFeedback>() ?? overlay.gameObject.AddComponent<BattleCombatFeedback>();
            return overlay;
        }
        var root = new GameObject("__BattleCombatFloatingNumbersCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        overlay = root.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.overrideSorting = true;
        overlay.sortingOrder = 5000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root.GetComponent<GraphicRaycaster>().enabled = false;
        // Independent host: death/despawn of a target cannot cancel its floating text.
        floatingNumberHost = root.AddComponent<BattleCombatFeedback>();
        return overlay;
    }

    private Mesh popupPose;

    void OnDestroy()
    {
        if (popupPose) Destroy(popupPose);
    }

    private Vector3 GetHeadPosition()
    {
        bool found = false;
        Bounds combined = new Bounds(transform.position, Vector3.zero);
        bool sampledCaster = TryGetComponent<SampledBossSpells>(out var boss);
        // Boss culling bounds include every attack pose. Sample only the body at impact.
        if (sampledCaster && boss.BodyRenderer && boss.BodyRenderer.sharedMesh)
        {
            var body = boss.BodyRenderer;
            if (!popupPose) popupPose = new Mesh { name = "Boss popup pose" };
            body.BakeMesh(popupPose);
            popupPose.RecalculateBounds();
            var bounds = popupPose.bounds;
            // Baked vertices are already scaled. Only rotate and translate them.
            var center = body.transform.position + body.transform.rotation * bounds.center;
            var up = body.transform.InverseTransformDirection(Vector3.up);
            var extent = bounds.extents;
            center.y += Mathf.Abs(up.x * extent.x) + Mathf.Abs(up.y * extent.y)
                      + Mathf.Abs(up.z * extent.z) + .1f;
            return center;
        }
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (sampledCaster && r is not SkinnedMeshRenderer) continue;
            if (r == null || r.gameObject.name.StartsWith("__EnemyOutline_")) continue;
            if (!found) { combined = r.bounds; found = true; }
            else combined.Encapsulate(r.bounds);
        }
        return found
            ? new Vector3(combined.center.x, combined.max.y + headOffset, combined.center.z)
            : transform.position + Vector3.up * (2f + headOffset);
    }

    private void SpawnNumber(string text, Color color, float verticalOffsetPixels = 0f)
    {
        if (TryGetComponent<SampledBossSpells>(out _) && (text == "DODGE" || text == "COUNTER ATTACK"))
            verticalOffsetPixels = 30f;
        Canvas canvas = GetOverlay();
        var popup = new GameObject("CombatNumber_" + text, typeof(RectTransform));
        popup.transform.SetParent(canvas.transform, false);
        var rect = (RectTransform)popup.transform;
        rect.pivot = new Vector2(0.5f, 0.5f);

        // Two TMP text layers provide a bright readable, glow-like look without requiring Bloom.
        TextMeshProUGUI glow = MakeText(popup.transform, "Glow", text, new Color(color.r, color.g, color.b, 0.38f), 53f);
        TextMeshProUGUI main = MakeText(popup.transform, "Number", text, color, 39f);
        rect.sizeDelta = new Vector2(Mathf.Ceil(main.preferredWidth) + 24f, 100f);
        main.outlineWidth = 0.22f;
        main.outlineColor = new Color(0.08f, 0.025f, 0.03f, 0.95f);
        // Run the animation on the persistent overlay, not on this target.
        // A killed enemy may be disabled or destroyed immediately after TakeDamage().
        floatingNumberHost.StartCoroutine(floatingNumberHost.AnimateNumber(
            rect, glow, main, GetHeadPosition(), numberDuration, numberRisePixels, verticalOffsetPixels));
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, string content, Color color, float size)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        var label = obj.GetComponent<TextMeshProUGUI>();
        label.text = content;
        label.fontSize = size;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap; label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private IEnumerator AnimateNumber(RectTransform rect, TextMeshProUGUI glow, TextMeshProUGUI main,
        Vector3 worldStart, float duration, float risePixels, float verticalOffsetPixels)
    {
        glow.enabled = false;

        float elapsed = 0f;
        Color normal = main.color;
        Color halo = glow.color;
        float xOffset = Random.Range(-15f, 15f);
        while (elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 screen = cam.WorldToScreenPoint(worldStart);
                if (screen.z > 0f)
                {
                    Vector2 pos;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        (RectTransform)overlay.transform,
                        screen,
                        null, out pos);
                    var bounds = ((RectTransform)overlay.transform).rect;
                    var half = rect.rect.size * 0.5f;
                    // Keep floating labels clear of the health portraits along the left edge.
                    float leftInset = pos.y + verticalOffsetPixels + risePixels > 0f ? 240f : 8f;
                    pos.x = Mathf.Clamp(pos.x + xOffset, bounds.xMin + leftInset + half.x, bounds.xMax - half.x - 8f);
                    pos.y = Mathf.Clamp(pos.y + verticalOffsetPixels + t * risePixels,
                        bounds.yMin + half.y, bounds.yMax - half.y);
                    rect.anchoredPosition = pos;
                }
                else
                {
                    rect.gameObject.SetActive(false);
                }
            }
            float opacity = t < 0.52f ? 1f : 1f - (t - 0.52f) / 0.48f;
            main.color = new Color(normal.r, normal.g, normal.b, normal.a * opacity);
            glow.color = new Color(halo.r, halo.g, halo.b, halo.a * opacity);
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (rect != null) Destroy(rect.gameObject);
    }

    private void OnDisable()
    {
        if (flashRoutine != null) { StopCoroutine(flashRoutine); flashRoutine = null; }
        RestoreColors();
    }
}

