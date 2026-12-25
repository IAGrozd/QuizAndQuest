using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;

// uGUI resets its static Selectable list on entering Play Mode. Preview
// controls can survive that reset and unregister twice when the stage closes.
[InitializeOnLoad]
internal static class PrefabStagePlayMode
{
    private const string ReturnPath = "QuizQuest.PrefabStagePlayMode.ReturnPath";

    static PrefabStagePlayMode()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null || !stage.prefabContentsRoot.GetComponentInChildren<Selectable>())
                return;

            var path = stage.assetPath;
            // Use Unity's normal save prompt for pending prefab edits.
            StageUtility.GoToMainStage();
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                EditorApplication.isPlaying = false;
                return;
            }
            SessionState.SetString(ReturnPath, path);
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            var path = SessionState.GetString(ReturnPath, "");
            SessionState.EraseString(ReturnPath);
            if (path.Length == 0) return;
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                    PrefabStageUtility.GetCurrentPrefabStage() == null &&
                    AssetDatabase.AssetPathExists(path))
                    PrefabStageUtility.OpenPrefab(path);
            };
        }
    }
}
