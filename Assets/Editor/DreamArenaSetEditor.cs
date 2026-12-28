using System.Collections.Generic;
using Script.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[CustomEditor(typeof(DreamArenaSet))]
public sealed class DreamArenaSetEditor : UnityEditor.Editor
{
    private const string Menu = "DreamDream/场地预览/";
    private static readonly string[] Maps = { "Domino", "CockroachesSea", "BlackAndWhite" };
    private static readonly string[] Labels = { "多米诺骨牌", "蟑螂海", "黑白格" };

    public override void OnInspectorGUI()
    {
        var set = (DreamArenaSet)target;
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("场地预览", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < Maps.Length; i++)
                {
                    using (new EditorGUI.DisabledScope(set.RootFor(Maps[i]) == null))
                        if (GUILayout.Button(Labels[i])) Preview(set, i);
                }
            }
        }
        EditorGUILayout.HelpBox("只切换场地实例，不重建或自动保存。展开实例调整物体，保存场景后生效。多米诺路线请开启 Scene 视图的 Gizmos。运行时以实际选图为准。", MessageType.Info);
    }

    [MenuItem(Menu + "多米诺骨牌")]
    private static void Domino() => PreviewCurrentScene(0);
    [MenuItem(Menu + "蟑螂海")]
    private static void Swarm() => PreviewCurrentScene(1);
    [MenuItem(Menu + "黑白格")]
    private static void Tiles() => PreviewCurrentScene(2);

    private static void PreviewCurrentScene(int index)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var set = DreamArenaSet.FindIn(SceneManager.GetActiveScene());
        if (set == null || set.RootFor(Maps[index]) == null)
        {
            Debug.LogWarning("请打开 BattleState 场景并检查 DreamArenaSet 的场地引用。");
            return;
        }
        Preview(set, index);
        Selection.activeGameObject = set.gameObject;
        SceneView.lastActiveSceneView?.FrameSelected();
    }

    private static void Preview(DreamArenaSet set, int index)
    {
        GameObject selected = set.RootFor(Maps[index]);
        if (selected == null || EditorApplication.isPlayingOrWillChangePlaymode) return;

        var changed = new List<GameObject>();
        foreach (string map in Maps)
        {
            var root = set.RootFor(map);
            if (root != null && root.activeSelf != (root == selected)) changed.Add(root);
        }
        if (changed.Count == 0) return;
        Undo.RecordObjects(changed.ToArray(), "预览场地：" + Labels[index]);
        set.ShowOnly(Maps[index]);
        foreach (var root in changed)
            if (PrefabUtility.IsPartOfPrefabInstance(root))
                PrefabUtility.RecordPrefabInstancePropertyModifications(root);
        EditorSceneManager.MarkSceneDirty(set.gameObject.scene);
        SceneView.RepaintAll();
    }
}
