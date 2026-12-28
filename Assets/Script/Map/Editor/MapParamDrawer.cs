using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Script.Map
{
    /// <summary>
    /// <see cref="MapParam"/> 的行内 Inspector：左边是字段名**下拉**，右边按字段真实类型换控件。
    ///
    /// 字段列表是从这一行地图的 <see cref="MapConfig.ruleHandlerTypeName"/> 反射出来的，
    /// 所以选不出不存在的字段，也不会把 float 填成 "abc"。
    /// 选中字段时会自动把值填成该字段的代码默认值，方便对照着改。
    /// </summary>
    [CustomPropertyDrawer(typeof(MapParam))]
    public class MapParamDrawer : PropertyDrawer
    {
        private const string NonePicked = "(未选字段)";

        /// <summary>每个 handler 类型缓存一个默认实例，只用来读字段默认值。</summary>
        private static readonly Dictionary<Type, object> DefaultInstances = new Dictionary<Type, object>();

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty fieldProp = property.FindPropertyRelative("field");
            SerializedProperty valueProp = property.FindPropertyRelative("value");

            Type handlerType = ResolveHandlerType(property);
            List<FieldInfo> fields = MapRuleHandler.ListTunableFields(handlerType);

            float line = EditorGUIUtility.singleLineHeight;
            float leftWidth = (position.width - 6f) * 0.55f;
            Rect left = new Rect(position.x, position.y, leftWidth, line);
            Rect right = new Rect(left.xMax + 6f, position.y, position.width - leftWidth - 6f, line);

            FieldInfo picked = DrawFieldPopup(left, fieldProp, valueProp, fields, handlerType);
            DrawValue(right, valueProp, picked);
        }

        // ── 字段名下拉 ────────────────────────────────────────────────────

        private static FieldInfo DrawFieldPopup(Rect rect, SerializedProperty fieldProp, SerializedProperty valueProp,
            List<FieldInfo> fields, Type handlerType)
        {
            string current = fieldProp.stringValue;

            if (fields.Count == 0)
            {
                // handler 类型没填 / 找不到 / 没有可配字段 → 退回纯文本，至少不挡着改。
                EditorGUI.PropertyField(rect, fieldProp, GUIContent.none);
                return null;
            }

            List<string> options = new List<string>(fields.Count + 2) { NonePicked };
            foreach (FieldInfo f in fields)
            {
                options.Add($"{f.Name}  ({TypeLabel(f.FieldType)})");
            }

            int selected = 0;
            FieldInfo picked = null;
            for (int i = 0; i < fields.Count; i++)
            {
                if (fields[i].Name != current) continue;
                selected = i + 1;
                picked = fields[i];
                break;
            }

            if (picked == null && !string.IsNullOrEmpty(current))
            {
                // 字段被改名/删掉了：把它显示出来并选中，别静悄悄丢掉配置。
                options.Add($"{current}  (字段不存在)");
                selected = options.Count - 1;
            }

            int next = EditorGUI.Popup(rect, selected, options.ToArray());
            if (next == selected) return picked;

            if (next == 0)
            {
                fieldProp.stringValue = "";
                return null;
            }

            if (next - 1 < fields.Count)
            {
                FieldInfo chosen = fields[next - 1];
                fieldProp.stringValue = chosen.Name;
                // 换字段就把值重置成该字段的代码默认值，避免留着上一个字段的值造成误读。
                valueProp.stringValue = DefaultText(handlerType, chosen);
                return chosen;
            }

            return picked;
        }

        // ── 值控件 ────────────────────────────────────────────────────────

        private static void DrawValue(Rect rect, SerializedProperty valueProp, FieldInfo picked)
        {
            if (picked == null)
            {
                EditorGUI.PropertyField(rect, valueProp, GUIContent.none);
                return;
            }

            Type t = picked.FieldType;
            string text = valueProp.stringValue;

            if (t == typeof(float))
            {
                MapRuleHandler.TryParseParam(text, t, out object parsed);
                float next = EditorGUI.DelayedFloatField(rect, parsed is float f ? f : 0f);
                valueProp.stringValue = next.ToString("R", CultureInfo.InvariantCulture);
                return;
            }

            if (t == typeof(int))
            {
                MapRuleHandler.TryParseParam(text, t, out object parsed);
                int next = EditorGUI.DelayedIntField(rect, parsed is int i ? i : 0);
                valueProp.stringValue = next.ToString(CultureInfo.InvariantCulture);
                return;
            }

            if (t == typeof(bool))
            {
                MapRuleHandler.TryParseParam(text, t, out object parsed);
                bool next = EditorGUI.Toggle(rect, parsed is bool b && b);
                valueProp.stringValue = next ? "true" : "false";
                return;
            }

            if (t.IsEnum)
            {
                MapRuleHandler.TryParseParam(text, t, out object parsed);
                Enum current = parsed as Enum ?? (Enum)Enum.GetValues(t).GetValue(0);
                Enum next = EditorGUI.EnumPopup(rect, current);
                valueProp.stringValue = next.ToString();
                return;
            }

            EditorGUI.PropertyField(rect, valueProp, GUIContent.none);
        }

        // ── 反射辅助 ──────────────────────────────────────────────────────

        /// <summary>
        /// 从参数所在的路径倒推出这一行地图的 handler 类型。
        /// 路径形如 <c>maps.Array.data[2].parameters.Array.data[0]</c>。
        /// </summary>
        private static Type ResolveHandlerType(SerializedProperty property)
        {
            const string marker = ".parameters.Array.data[";
            string path = property.propertyPath;
            int idx = path.IndexOf(marker, StringComparison.Ordinal);
            if (idx < 0) return null;

            string mapPath = path.Substring(0, idx);   // maps.Array.data[2]
            int open = mapPath.LastIndexOf('[');
            int close = mapPath.LastIndexOf(']');
            if (open < 0 || close <= open) return null;

            if (!int.TryParse(mapPath.Substring(open + 1, close - open - 1), out int mapIndex)) return null;

            string listName = mapPath.Substring(0, mapPath.IndexOf('.'));
            SerializedProperty list = property.serializedObject.FindProperty(listName);
            if (list == null || !list.isArray || mapIndex >= list.arraySize) return null;

            SerializedProperty typeName = list.GetArrayElementAtIndex(mapIndex)
                .FindPropertyRelative("ruleHandlerTypeName");
            return typeName == null ? null : MapRuleHandler.ResolveHandlerType(typeName.stringValue);
        }

        private static string DefaultText(Type handlerType, FieldInfo field)
        {
            object instance = GetDefaultInstance(handlerType);
            if (instance == null) return "";

            object value = field.GetValue(instance);
            if (value is float f) return f.ToString("R", CultureInfo.InvariantCulture);
            if (value is bool b) return b ? "true" : "false";
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }

        private static object GetDefaultInstance(Type handlerType)
        {
            if (handlerType == null) return null;
            if (DefaultInstances.TryGetValue(handlerType, out object cached)) return cached;

            object instance = null;
            try
            {
                instance = Activator.CreateInstance(handlerType);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapParamDrawer] 无法实例化 {handlerType.Name} 读默认值：{e.Message}");
            }

            DefaultInstances[handlerType] = instance;
            return instance;
        }

        private static string TypeLabel(Type t)
        {
            if (t == typeof(float)) return "float";
            if (t == typeof(int)) return "int";
            if (t == typeof(bool)) return "bool";
            if (t == typeof(string)) return "string";
            return t.Name;
        }
    }
}
