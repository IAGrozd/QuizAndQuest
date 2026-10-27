#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EnemyAuthoring))]
public sealed class EnemyAuthoringEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space(8);
        var authoring = (EnemyAuthoring)target;
        if (GUILayout.Button("Reload from XML")) Execute(() => XmlDataSync.LoadEnemy(authoring));
        if (GUILayout.Button("Save to XML")) Execute(() => XmlDataSync.SaveEnemy(authoring));
    }
    private static void Execute(Action action)
    {
        try { action(); Debug.Log("[Quiz & Quest] XML operation succeeded."); }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("XML Error", e.Message, "OK"); }
    }
}
#endif
