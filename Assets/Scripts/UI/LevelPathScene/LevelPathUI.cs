using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class LevelPathUI : MonoBehaviour
{
    [Header("Zone Panels - In Order")]
    [SerializeField] private GameObject[] zonePanels;
    [SerializeField]
    private string[] zoneIds =
    {
        "english", "sport", "geography", "history", "artculture",
        "biology", "mathematics", "logic", "chemistry", "physics"
    };

    [Header("Navigation Buttons")]
    [SerializeField] private Button leftArrowButton;
    [SerializeField] private Button rightArrowButton;
    [SerializeField] private GameObject settingsPanel;
    [Header("Optional Zone Name")]
    [SerializeField] private TMP_Text zoneNameText;

    private int currentZoneIndex;

    private void Start()
    {
        LevelProgressSystem progress = GameManager.Instance != null
            ? GameManager.Instance.GetComponent<LevelProgressSystem>() : null;

        int startIndex = 0;
        if (progress != null && progress.IsReady)
        {
            for (int i = 0; i < zoneIds.Length; i++)
                if (zoneIds[i] == progress.LastCompletedZoneId)
                {
                    startIndex = i;
                    break;
                }
        }
        ShowZone(startIndex);
    }

    public void ShowZone(int index)
    {
        if (zonePanels == null || zonePanels.Length == 0) return;
        currentZoneIndex = Mathf.Clamp(index, 0, zonePanels.Length - 1);
        SceneAudio.SelectIsland(currentZoneIndex);
        for (int i = 0; i < zonePanels.Length; i++)
            if (zonePanels[i] != null) zonePanels[i].SetActive(i == currentZoneIndex);

        if (leftArrowButton != null) leftArrowButton.interactable = currentZoneIndex > 0;
        if (rightArrowButton != null) rightArrowButton.interactable = currentZoneIndex < zonePanels.Length - 1;
        if (zoneNameText != null && currentZoneIndex < zoneIds.Length)
        {
            string id = zoneIds[currentZoneIndex];
            zoneNameText.text = id == "artculture" ? "Art & Culture" :
                char.ToUpperInvariant(id[0]) + id.Substring(1);
        }
    }

    public void ReturnToMenu()
    {
        if (!settingsPanel.activeSelf) SceneManager.LoadScene("SampleScene");
    }

    public void OpenSettings() => settingsPanel.SetActive(true);

    private void Update()
    {
        if (settingsPanel && Input.GetKeyDown(KeyCode.Escape))
            settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    public void NextZone() => ShowZone(currentZoneIndex + 1);
    public void PreviousZone() => ShowZone(currentZoneIndex - 1);
}

