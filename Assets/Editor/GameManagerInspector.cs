using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GameManager))]
public sealed class GameManagerInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var manager = (GameManager)target;
        if (!Application.isPlaying || manager != GameManager.Instance) return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Play Mode • Testing", EditorStyles.boldLabel);
        var progress = manager.Progress;
        if (progress && progress.TestAccess)
            EditorGUILayout.HelpBox("Everything is unlocked until you exit Play Mode. Progress and inventory changes will not be saved.", MessageType.Info);

        using (new EditorGUI.DisabledScope(!manager.IsReady || !progress || !progress.IsReady))
        {
            if (GUILayout.Button(progress && progress.TestAccess
                ? "Refill each item to 99"
                : "Unlock all levels, heroes, and items"))
                manager.UnlockAllForTesting();
        }
    }
}
