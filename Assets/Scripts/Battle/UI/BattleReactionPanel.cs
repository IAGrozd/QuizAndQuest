using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Keyboard quick-time event displayed during an enemy attack.
// Works with Project Settings > Active Input Handling = Both (as configured in this project).
public class BattleReactionPanel : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text instructionText;
    [SerializeField] private TMP_Text keyText;
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private Slider countdownSlider; // optional

    private static readonly KeyCode[] Keys = { KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.F };
    private float remaining;
    private float total;
    private KeyCode expected;
    public bool IsActive { get; private set; }
    public bool IsResolved { get; private set; }
    public bool Succeeded { get; private set; }

    private void Awake() { Hide(); }

    public void Begin(float seconds)
    {
        QuestTutorial.Point(marker => marker.Mark(keyText));
        Hide();
        total = Mathf.Max(0.1f, seconds);
        remaining = total;
        expected = Keys[Random.Range(0, Keys.Length)];
        IsResolved = false;
        Succeeded = false;
        IsActive = true;
        if (panel != null) panel.SetActive(true);
        if (instructionText != null) instructionText.text = "Enemy attack! Press the key in time:";
        if (keyText != null) keyText.text = expected.ToString().ToUpperInvariant();
        RefreshDisplay();
    }

    private void Update()
    {
        if (!IsActive || BattlePause.BlockInput) return;
        // A wrong key counts as a failed reaction; no key before timeout also fails.
        foreach (KeyCode key in Keys)
        {
            if (!Input.GetKeyDown(key)) continue;
            Resolve(key == expected);
            return;
        }
        remaining = Mathf.Max(0, remaining - Time.unscaledDeltaTime);
        RefreshDisplay();
        if (remaining <= 0f) Resolve(false);
    }

    private void RefreshDisplay()
    {
        if (countdownText != null) countdownText.text = remaining.ToString("0.0") + "s";
        if (countdownSlider != null) countdownSlider.value = remaining / total;
    }

    private void Resolve(bool success)
    {
        Succeeded = success;
        if (!success) GameSounds.Play(GameSounds.Bank?.Wrong);
        IsResolved = true;
        IsActive = false;
        if (panel != null) panel.SetActive(false);
    }

    public void Hide()
    {
        IsActive = false;
        if (panel != null) panel.SetActive(false);
    }
}
