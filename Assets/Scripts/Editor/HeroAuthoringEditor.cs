#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(HeroAuthoring))]
public sealed class HeroAuthoringEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space(8);
        var authoring = (HeroAuthoring)target;
        if (GUILayout.Button("Reload from XML")) Execute(() => XmlDataSync.LoadHero(authoring));
        if (GUILayout.Button("Save to XML")) Execute(() => XmlDataSync.SaveHero(authoring));
        EditorGUILayout.HelpBox("Save to XML rewrites Heroes.xml and creates Heroes.xml.bak. Do not edit the same XML file simultaneously with your teammate.", MessageType.Info);
    }
    private static void Execute(Action action)
    {
        try { action(); Debug.Log("[Quiz & Quest] XML operation succeeded."); }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("XML Error", e.Message, "OK"); }
    }
}
#endif
