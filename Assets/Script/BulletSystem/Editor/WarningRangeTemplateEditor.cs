using DreamNet;
using Script.Charactor.Pattern;
using UnityEditor;
using UnityEngine;

namespace Script.BulletSystemEditor
{
    [CustomEditor(typeof(WarningRangeTemplate))]
    public sealed class WarningRangeTemplateEditor : UnityEditor.Editor
    {
        private static readonly string[] Shapes = { "圆形", "矩形", "扇形", "圆环", "十字形" };

        public override void OnInspectorGUI()
        {
            var template = (WarningRangeTemplate)target;
            if (DrawFields(template))
                foreach (var window in Resources.FindObjectsOfTypeAll<BulletPatternEditorWindow>()) window.Repaint();
            var range = template.Resolve();
            EditorGUILayout.HelpBox("尺寸由所有引用此模板的图层共享。朝向在各图层单独设置。", MessageType.Info);
            var rect = GUILayoutUtility.GetRect(1f, 160f, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(rect, new Color(0.09f, 0.11f, 0.16f));
            var bounds = WarningGeometry.Bounds(range);
            float scale = Mathf.Min((rect.width - 24f) / bounds.width, (rect.height - 24f) / bounds.height);
            Vector2 pivot = rect.center - new Vector2(bounds.center.x, -bounds.center.y) * scale;
            Handles.BeginGUI();
            Outline(range, pivot, scale, 1f, new Color(1f, 0.58f, 0.25f));
            Handles.EndGUI();
            EditorGUI.DrawRect(new Rect(pivot.x - 2.5f, pivot.y - 2.5f, 5f, 5f), Color.white);
            GUI.Label(rect, " +Z ↑    白点：落点", EditorStyles.whiteMiniLabel);
        }

        internal static void DrawSlot(EmitLayer layer)
        {
            layer.rangeTemplate = (WarningRangeTemplate)EditorGUILayout.ObjectField(
                new GUIContent("范围模板", "留空时沿用原圆形和作用半径。"), layer.rangeTemplate, typeof(WarningRangeTemplate), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(layer.rangeTemplate == null ? "新建范围模板…" : "复制为独立模板…"))
                {
                    var path = EditorUtility.SaveFilePanelInProject("保存范围模板", "WarningRange", "asset", "为范围模板选择保存位置");
                    if (!string.IsNullOrEmpty(path))
                    {
                        layer.rangeTemplate = CreateRange(path, layer.rangeTemplate);
                        EditorGUIUtility.PingObject(layer.rangeTemplate);
                        GUI.changed = true;
                    }
                }
                if (layer.rangeTemplate != null && GUILayout.Button("定位模板"))
                {
                    Selection.activeObject = layer.rangeTemplate;
                    EditorGUIUtility.PingObject(layer.rangeTemplate);
                }
            }
            if (layer.rangeTemplate == null)
            {
                layer.areaRadius = Mathf.Clamp(EditorGUILayout.FloatField("作用半径", layer.areaRadius), 0.1f, BattleFrame.MaxAreaRadius);
                return;
            }
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("共享模板 · 修改会影响所有引用它的图层", EditorStyles.miniBoldLabel);
                DrawFields(layer.rangeTemplate);
            }
            if (layer.rangeTemplate.Resolve().Directional)
            {
                layer.rangeYaw = EditorGUILayout.Slider(new GUIContent("范围朝向（度）", "0° 朝 +Z，90° 朝 +X。扇形从落点向前展开。"), layer.rangeYaw, -180f, 180f);
                layer.rangeFollowsEmitter = EditorGUILayout.Toggle(new GUIContent("朝向相对发射器", "使用发射时的朝向，已经出现的预警不会跟随旋转。"), layer.rangeFollowsEmitter);
            }
            if (layer.rangeTemplate.shape != AreaShape.Circle && (layer.warningEffect != null || layer.impactEffect != null))
                EditorGUILayout.HelpBox("附加特效不会裁剪成范围形状。请检查特效是否会遮住边界，或留空使用默认提示。", MessageType.Info);
        }

        internal static WarningRangeTemplate CreateRange(string path, WarningRangeTemplate source)
        {
            var value = source == null ? CreateInstance<WarningRangeTemplate>() : Instantiate(source);
            AssetDatabase.CreateAsset(value, AssetDatabase.GenerateUniqueAssetPath(path));
            AssetDatabase.SaveAssetIfDirty(value);
            return value;
        }

        private static bool DrawFields(WarningRangeTemplate template)
        {
            EditorGUI.BeginChangeCheck();
            var shape = (AreaShape)EditorGUILayout.Popup("范围形状", (int)template.shape, Shapes);
            float width = template.width, length = template.length, radius = template.radius;
            float inner = template.innerRadius, angle = template.angle;
            switch (shape)
            {
                case AreaShape.Rectangle:
                case AreaShape.Cross:
                    bool cross = shape == AreaShape.Cross;
                    length = Mathf.Clamp(EditorGUILayout.FloatField(cross ? "总跨度" : "长度（Z）", length), 0.2f, BattleFrame.MaxAreaRadius * 2f);
                    width = Mathf.Clamp(EditorGUILayout.FloatField(cross ? "臂宽" : "宽度（X）", width), 0.2f, cross ? length : BattleFrame.MaxAreaRadius * 2f);
                    break;
                default:
                    radius = Mathf.Clamp(EditorGUILayout.FloatField(shape == AreaShape.Ring ? "外半径" : "半径", radius), 0.1f, BattleFrame.MaxAreaRadius);
                    if (shape == AreaShape.Ring)
                        inner = Mathf.Clamp(EditorGUILayout.FloatField("内半径（中心安全）", inner), 0.05f, radius - 0.05f);
                    if (shape == AreaShape.Sector)
                        angle = EditorGUILayout.Slider("扇形夹角（度）", angle, 1f, 360f);
                    break;
            }
            if (!EditorGUI.EndChangeCheck()) return false;
            Undo.RecordObject(template, "Edit Warning Range");
            template.shape = shape;
            template.length = length;
            template.width = width;
            template.radius = radius;
            template.innerRadius = inner;
            template.angle = angle;
            EditorUtility.SetDirty(template);
            SceneView.RepaintAll();
            return true;
        }

        internal static void Outline(AreaRange range, Vector2 center, float scale, float fill, Color color)
        {
            using (new Handles.DrawingScope(color))
                WarningGeometry.DrawOutline(range, fill, (a, b) => Handles.DrawLine(
                    center + new Vector2(a.x, -a.y) * scale, center + new Vector2(b.x, -b.y) * scale));
        }
    }
}
