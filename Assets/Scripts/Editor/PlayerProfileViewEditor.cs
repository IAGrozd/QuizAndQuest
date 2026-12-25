using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PlayerProfileView))]
public class PlayerProfileViewEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var view = (PlayerProfileView)target;
        if (!Application.isPlaying && view.heroesPage && view.enemiesPage)
        {
            if (EditorUtility.IsPersistent(view))
            {
                if (GUILayout.Button("Open portrait gallery prefab"))
                    AssetDatabase.OpenAsset(view.gameObject);
            }
            else
            {
                EditorGUILayout.LabelField("Gallery preview", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Heroes")) Preview(view, true);
                    if (GUILayout.Button("Enemies")) Preview(view, false);
                }
                EditorGUILayout.HelpBox("Edit each Icon image in the hierarchy. Portrait IDs link icons to saved progress.", MessageType.Info);
            }
        }
        DrawDefaultInspector();
    }

    static void Preview(PlayerProfileView view, bool heroes)
    {
        var page = view.heroesPage.gameObject;
        var a = view.heroesTab.image;
        var b = view.enemiesTab.image;
        Object[] targets = { view.gallery, view.rename, page, view.enemiesPage, a, b };
        Undo.RecordObjects(targets, "Switch portrait gallery preview");
        view.gallery.SetActive(true);
        view.rename.SetActive(false);
        page.SetActive(heroes);
        view.enemiesPage.SetActive(!heroes);
        a.color = heroes ? view.activeTab : view.inactiveTab;
        b.color = heroes ? view.inactiveTab : view.activeTab;
        foreach (var item in targets)
            if (PrefabUtility.IsPartOfPrefabInstance(item))
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
    }
}
