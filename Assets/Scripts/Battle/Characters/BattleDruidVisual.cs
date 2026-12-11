using System;
using System.Collections;
using UnityEngine;

// A Druid visually copies the SELECTED ally, including that ally's real materials,
// skeleton and Animator Controller. Gameplay remains on the original Druid object.
public class BattleDruidVisual : MonoBehaviour
{
    // Kept for compatibility with the previous Inspector version; no entries are required.
    [Serializable]
    public class FormVisual
    {
        public string className;
        public GameObject visualPrefab;
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public Vector3 localScale = Vector3.one;
    }

    private Renderer[] originalRenderers;
    private bool[] originalRendererStates;
    private Animator originalAnimator;
    private bool originalAnimatorEnabled;
    private BattleCharacterAnimator battleAnimator;
    private GameObject visualContainer;
    private Coroutine switchRoutine;

    // Existing BattleTurnManager calls this when the Druid is registered.
    public void Configure(FormVisual[] unusedForms = null)
    {
        if (originalRenderers != null) return;

        battleAnimator = GetComponent<BattleCharacterAnimator>();
        if (battleAnimator == null) battleAnimator = gameObject.AddComponent<BattleCharacterAnimator>();
        originalAnimator = battleAnimator.CurrentAnimator;
        if (originalAnimator == null) originalAnimator = GetComponentInChildren<Animator>(true);
        if (originalAnimator != null) originalAnimatorEnabled = originalAnimator.enabled;

        originalRenderers = GetComponentsInChildren<Renderer>(true);
        originalRendererStates = new bool[originalRenderers.Length];
        for (int i = 0; i < originalRenderers.Length; i++)
            originalRendererStates[i] = originalRenderers[i] != null && originalRenderers[i].enabled;
    }

    // The chosen teammate is already spawned in the scene. We need NO prefab list.
    public bool ApplyForm(string className, GameObject selectedAlly)
    {
        if (selectedAlly == null || selectedAlly == gameObject)
        {
            Debug.LogWarning("BattleDruidVisual: no valid selected ally to copy.", this);
            return false;
        }
        if (originalRenderers == null) Configure();
        if (selectedAlly.GetComponentInChildren<Animator>(true) == null)
        {
            Debug.LogWarning($"BattleDruidVisual: {selectedAlly.name} has no Animator.", this);
            return false;
        }

        RestoreOriginal();
        switchRoutine = StartCoroutine(CreateVisualCopy(selectedAlly, className));
        return true;
    }

    private IEnumerator CreateVisualCopy(GameObject selectedAlly, string className)
    {
        // Instantiate under an INACTIVE holder. This prevents cloned combat scripts
        // from running Awake/OnEnable while we strip them away.
        visualContainer = new GameObject("Druid_Visual_" + className);
        visualContainer.transform.SetParent(transform, false);
        visualContainer.SetActive(false);

        GameObject clone = Instantiate(selectedAlly, visualContainer.transform);
        clone.name = "Visual_" + className;
        clone.transform.localPosition = Vector3.zero;
        clone.transform.localRotation = Quaternion.identity;

        // Source and Druid have their own root scale. Cancel the Druid parent's
        // scale to make the copy appear at the source hero's normal world size.
        Vector3 druidScale = transform.lossyScale;
        Vector3 copiedScale = selectedAlly.transform.lossyScale;
        clone.transform.localScale = new Vector3(
            SafeDivide(copiedScale.x, druidScale.x),
            SafeDivide(copiedScale.y, druidScale.y),
            SafeDivide(copiedScale.z, druidScale.z));

        Animator copiedAnimator = clone.GetComponentInChildren<Animator>(true);
        if (copiedAnimator == null)
        {
            Debug.LogWarning("BattleDruidVisual: copied ally has no Animator.", this);
            RestoreOriginal();
            yield break;
        }

        // NEVER permit the cloned BattleUnit / CombatStats / movement / AI / UI
        // to become active. The Druid's existing components remain authoritative.
        foreach (MonoBehaviour behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
        {
            behaviour.enabled = false;
            Destroy(behaviour);
        }
        foreach (Collider collider in clone.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
            Destroy(collider);
        }
        foreach (Rigidbody rb in clone.GetComponentsInChildren<Rigidbody>(true))
        {
            rb.isKinematic = true;
            rb.detectCollisions = false;
            Destroy(rb);
        }
        foreach (AudioSource audio in clone.GetComponentsInChildren<AudioSource>(true))
        {
            audio.enabled = false;
            Destroy(audio);
        }

        // Unity's Destroy is deferred to frame-end, so wait one frame before
        // activating the purely visual copy.
        yield return null;
        if (visualContainer == null) yield break;

        if (originalAnimator != null) originalAnimator.enabled = false;
        foreach (Renderer renderer in originalRenderers)
            if (renderer != null) renderer.enabled = false;

        copiedAnimator.applyRootMotion = false;
        visualContainer.SetActive(true);
        battleAnimator.UseAnimator(copiedAnimator);
        switchRoutine = null;
        Debug.Log($"Druid now visually and animationally copies {selectedAlly.name} ({className}).", this);
    }

    private static float SafeDivide(float numerator, float denominator)
    {
        return Mathf.Abs(denominator) > 0.0001f ? numerator / denominator : 1f;
    }

    public void RestoreOriginal()
    {
        if (switchRoutine != null)
        {
            StopCoroutine(switchRoutine);
            switchRoutine = null;
        }
        if (originalRenderers != null)
            for (int i = 0; i < originalRenderers.Length; i++)
                if (originalRenderers[i] != null) originalRenderers[i].enabled = originalRendererStates[i];

        if (originalAnimator != null)
        {
            originalAnimator.enabled = originalAnimatorEnabled;
            if (battleAnimator != null) battleAnimator.UseAnimator(originalAnimator);
        }
        if (visualContainer != null)
        {
            visualContainer.SetActive(false);
            Destroy(visualContainer);
            visualContainer = null;
        }
    }

    private void OnDestroy()
    {
        if (visualContainer != null) Destroy(visualContainer);
    }
}
