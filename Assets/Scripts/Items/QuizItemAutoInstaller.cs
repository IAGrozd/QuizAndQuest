using UnityEngine;
using UnityEngine.SceneManagement;

// Lives on persistent GameManager; adds UI only to the actual SelectedItemsPanel.
// No manual component installation is needed.
public sealed class QuizItemAutoInstaller : MonoBehaviour
{
    private void OnEnable() { SceneManager.sceneLoaded += OnLoaded; }
    private void OnDisable() { SceneManager.sceneLoaded -= OnLoaded; }
    private void Start() { Install(SceneManager.GetActiveScene()); }
    private void OnLoaded(Scene scene, LoadSceneMode mode) { Install(scene); }

    private void Install(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform panel = Find(root.transform, "SelectedItemsPanel");
            if (panel == null) continue;
            QuizItemLoadoutUI ui = panel.GetComponent<QuizItemLoadoutUI>();
            if (ui == null) ui = panel.gameObject.AddComponent<QuizItemLoadoutUI>();
            ui.Configure(panel);
            return;
        }
    }

    private static Transform Find(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;
        foreach (Transform child in parent)
        {
            Transform match = Find(child, name);
            if (match != null) return match;
        }
        return null;
    }
}
