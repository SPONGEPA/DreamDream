#if UNITY_EDITOR
using Script.Charactor;
using UnityEditor;
using UnityEngine;

namespace Script.BulletSystemEditor
{
    /// <summary>
    /// PatternSpawner 的自定义 Inspector：
    ///  - 一键打开弹幕编辑器编辑当前 pattern；
    ///  - 运行时提供“测试发射”按钮，方便在 Play 模式下快速验证。
    /// </summary>
    [CustomEditor(typeof(PatternSpawner))]
    public class PatternSpawnerInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var spawner = (PatternSpawner)target;

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(spawner.Pattern == null))
            {
                if (GUILayout.Button("在弹幕编辑器中打开"))
                {
                    BulletPatternEditorWindow.Open();
                    Selection.activeObject = spawner.Pattern;
                }
            }

            if (spawner.Pattern != null)
            {
                EditorGUILayout.HelpBox(
                    $"单波子弹数：{spawner.Pattern.GetShotCountPerWave()}，共 {Mathf.Max(1, spawner.Pattern.waveCount)} 波。",
                    MessageType.Info);
            }

            EditorGUILayout.HelpBox(
                "独立测试模式：勾选 standaloneTest 后可在空场景直接预览弹幕（直接 Instantiate 预制体，" +
                "不做归属/伤害/回收，子弹按 testBulletLifetime 自动销毁）。正式战斗请取消勾选，走对象池管线。",
                MessageType.None);

            if (Application.isPlaying)
            {
                EditorGUILayout.Space();
                if (GUILayout.Button("测试发射 (BeginSpawn)"))
                {
                    spawner.BeginSpawn();
                }
                if (GUILayout.Button("停止 (StopSpawn)"))
                {
                    spawner.StopSpawn();
                }
            }
        }
    }
}
#endif
