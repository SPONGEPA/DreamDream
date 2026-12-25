using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Script.Map.Editor
{
    [CustomEditor(typeof(MapBoundary))]
    public sealed class MapBoundaryEditor : UnityEditor.Editor
    {
        private readonly BoxBoundsHandle _box = new BoxBoundsHandle { axes = PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Z };

        [InitializeOnLoadMethod]
        private static void WatchChanges()
        {
            ObjectChangeEvents.changesPublished += RefreshEditedMaps;
            EditorApplication.hierarchyChanged += RefreshHierarchy;
        }

        private static void RefreshHierarchy()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var item in Resources.FindObjectsOfTypeAll<MapBoundary>())
                if (item.gameObject.scene.IsValid()) item.Invalidate();
        }

        private static void RefreshEditedMaps(ref ObjectChangeEventStream stream)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeGameObjectOrComponentProperties) continue;
                stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var change);
                var item = EditorUtility.InstanceIDToObject(change.instanceId);
                var go = item as GameObject;
                if (item is Component component) go = component.gameObject;
                if (go == null) continue;
                var boundary = go.GetComponentInParent<MapBoundary>(true);
                if (boundary != null) boundary.Invalidate();
            }
        }

        private void Field(string name) => EditorGUILayout.PropertyField(serializedObject.FindProperty(name));

        public override void OnInspectorGUI()
        {
            var boundary = (MapBoundary)target;
            serializedObject.Update();
            Field("mode");
            var mode = (MapBoundary.Mode)serializedObject.FindProperty("mode").enumValueIndex;
            if (mode == MapBoundary.Mode.Ground || mode == MapBoundary.Mode.Walls) Field("ground");
            if (mode == MapBoundary.Mode.Children || mode == MapBoundary.Mode.Walls)
            {
                Field("source");
                Field("layers");
                EditorGUILayout.HelpBox(mode == MapBoundary.Mode.Walls
                    ? "指定外围墙体的父节点。长墙沿地图 X/Z 排列，取最外四面墙的内沿。可选地面用于限幅和高度。"
                    : "合并来源及其有效子节点的碰撞体，忽略触发器、禁用项和未选图层。", MessageType.Info);
            }
            if (mode == MapBoundary.Mode.Custom)
            {
                Field("customCenter");
                Field("customSize");
                EditorGUILayout.HelpBox("在 Scene 中拖动矩形四边调整大小，拖动中心移动。绿色框为应用边距后的范围。", MessageType.Info);
            }
            Field("padding");
            if (serializedObject.ApplyModifiedProperties()) Recalculate(boundary);
            if (boundary.TryGetBounds(out var area))
            {
                EditorGUILayout.LabelField("世界中心", area.Center.ToString("F2"));
                EditorGUILayout.LabelField("宽 × 深", $"{area.Size.x:F2} × {area.Size.y:F2}");
            }
            else EditorGUILayout.HelpBox(boundary.Error, MessageType.Warning);
            if (GUILayout.Button("重新计算边界")) Recalculate(boundary);
            Transform origin = mode == MapBoundary.Mode.Custom ? boundary.transform : mode == MapBoundary.Mode.Ground
                ? (boundary.ground == null ? null : boundary.ground.transform) : boundary.source;
            using (new EditorGUI.DisabledScope(origin == null))
            {
                if (GUILayout.Button("定位边界来源"))
                {
                    EditorGUIUtility.PingObject(origin.gameObject);
                    if (SceneView.lastActiveSceneView != null)
                        SceneView.lastActiveSceneView.Frame(new Bounds(origin.position, Vector3.one * 4f), false);
                }
            }
        }

        private static void Recalculate(MapBoundary boundary)
        {
            boundary.Refresh();
            SceneView.RepaintAll();
        }

        private void OnSceneGUI()
        {
            var boundary = (MapBoundary)target;
            if (boundary.mode != MapBoundary.Mode.Custom) return;
            using (new Handles.DrawingScope(Color.cyan, boundary.transform.localToWorldMatrix))
            {
                _box.center = boundary.customCenter;
                _box.size = new Vector3(boundary.customSize.x, 0f, boundary.customSize.y);
                EditorGUI.BeginChangeCheck();
                _box.DrawHandle();
                Vector3 center = Handles.PositionHandle(_box.center, Quaternion.identity);
                if (!EditorGUI.EndChangeCheck()) return;
                Undo.RecordObject(boundary, "调整地图边界");
                boundary.customCenter = center;
                boundary.customSize = new Vector2(Mathf.Max(0.01f, _box.size.x), Mathf.Max(0.01f, _box.size.z));
                PrefabUtility.RecordPrefabInstancePropertyModifications(boundary);
                Recalculate(boundary);
            }
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void Draw(MapBoundary boundary, GizmoType type)
        {
            if (SceneView.currentDrawingSceneView == null || !boundary.isActiveAndEnabled) return;
            if (!boundary.TryGetBounds(out var area)) return;
            using (new Handles.DrawingScope(Color.green, Matrix4x4.TRS(area.Center, area.Rotation, Vector3.one)))
                Handles.DrawWireCube(Vector3.zero, new Vector3(area.Size.x, 0f, area.Size.y));
        }
    }
}
