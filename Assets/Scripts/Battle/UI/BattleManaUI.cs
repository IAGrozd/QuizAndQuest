using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Connect to the existing ManaPanel > Pool Image. Does not create a new UI.
public class BattleManaUI : MonoBehaviour
{
    [SerializeField] private BattleManaManager manaManager;
    [SerializeField] private Image pool;
    [SerializeField] private TMP_Text manaText;

    private void Awake()
    {
        if (manaManager == null) manaManager = FindFirstObjectByType<BattleManaManager>();
    }

    private void OnEnable()
    {
        if (manaManager == null) manaManager = FindFirstObjectByType<BattleManaManager>();
        if (manaManager != null) manaManager.OnManaChanged += Refresh;
        Refresh(manaManager != null ? manaManager.CurrentMana : 0,
                manaManager != null ? manaManager.MaxMana : 0);
    }

    private void OnDisable()
    {
        if (manaManager != null) manaManager.OnManaChanged -= Refresh;
    }

    private void Refresh(int current, int maximum)
    {
        if (manaText != null) manaText.text = $"{current}/{maximum}";
        if (pool == null) return;
        if (pool.type != Image.Type.Filled)
        {
            Debug.LogWarning("BattleManaUI: Set Pool Image Type to Filled in Inspector.", this);
            return;
        }
        pool.fillAmount = maximum > 0 ? Mathf.Clamp01((float)current / maximum) : 0f;
    }
}
