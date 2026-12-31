#if UNITY_EDITOR
using System.Collections.Generic;
using Script.Charactor;
using Script.Charactor.Pattern;
using Script.Charactor.Bullet;
using UnityEditor;
using UnityEngine;

namespace Script.BulletSystemEditor
{
    /// <summary>
    /// 弹幕编辑器窗口。
    /// 打开方式：菜单 Tools/弹幕编辑器 (Bullet Pattern Editor)。
    /// 功能：
    ///  - 新建 / 加载 / 保存 BulletPatternData 资产；
    ///  - 编辑整体节奏（延时 / 频率 / 波次 / 循环）；
    ///  - 编辑多层弹幕（发射点、发射方向、发射矩阵、子弹数量、子弹类型等）；
    ///  - 实时 2D 预览发射点与方向，快速迭代出有趣的弹幕。
    /// </summary>
    public class BulletPatternEditorWindow : EditorWindow
    {
        private BulletPatternData m_Target;
        private Vector2 m_LeftScroll;
        private readonly List<BulletShot> m_PreviewShots = new List<BulletShot>(512);

        private readonly List<PatternArea> m_PreviewAreas = new List<PatternArea>();
        private readonly Vector3[] m_Targets = new Vector3[1];
        private Vector2 m_PlayerXZ = new Vector2(3f, 1f);
        private float m_Progress = 0.5f, m_PreviewTime;
        private int m_Seed;
        private Rect m_Field = new Rect(-12f, -6f, 24f, 16f);
        private string[] m_BulletOptions;
        private int[] m_BulletIds;

        private void OnEnable() => Undo.undoRedoPerformed += Repaint;
        private void OnDisable() => Undo.undoRedoPerformed -= Repaint;

        // 预览参数
        private float m_PreviewScale = 24f;   // 每世界单位对应的像素
        private int m_PreviewWave = 0;        // 预览第几波
        private bool m_ShowDirections = true;

        [MenuItem("Tools/弹幕编辑器 (Bullet Pattern Editor)")]
        public static void Open()
        {
            var window = GetWindow<BulletPatternEditorWindow>("弹幕编辑器");
            window.minSize = new Vector2(760, 520);
            window.Show();
        }

        /// <summary>支持双击资产直接打开编辑器。</summary>
        [UnityEditor.Callbacks.OnOpenAsset]
        public static bool OnOpenAsset(int instanceID, int line)
        {
            var data = EditorUtility.InstanceIDToObject(instanceID) as BulletPatternData;
            if (data != null)
            {
                var window = GetWindow<BulletPatternEditorWindow>("弹幕编辑器");
                window.m_Target = data;
                window.Show();
                return true;
            }
            return false;
        }

        private void OnGUI()
        {
            DrawToolbar();

            EditorGUILayout.BeginHorizontal();
            {
                // 左侧：数据编辑
                EditorGUILayout.BeginVertical(GUILayout.Width(position.width * 0.5f));
                DrawEditorPanel();
                EditorGUILayout.EndVertical();

                // 右侧：预览
                EditorGUILayout.BeginVertical();
                DrawPreviewPanel();
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndHorizontal();
        }

        // ---------------- 工具栏 ----------------
        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            {
                if (GUILayout.Button("新建", EditorStyles.toolbarButton, GUILayout.Width(60)))
                {
                    CreateNewAsset();
                }

                EditorGUI.BeginChangeCheck();
                var newTarget = (BulletPatternData)EditorGUILayout.ObjectField(
                    m_Target, typeof(BulletPatternData), false, GUILayout.MinWidth(200));
                if (EditorGUI.EndChangeCheck())
                {
                    m_Target = newTarget;
                }

                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(m_Target == null))
                {
                    if (GUILayout.Button("保存", EditorStyles.toolbarButton, GUILayout.Width(60)))
                    {
                        Save();
                    }
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        // ---------------- 左侧编辑面板 ----------------
        private void DrawEditorPanel()
        {
            if (m_Target == null)
            {
                EditorGUILayout.HelpBox("请在上方新建或拖入一个 BulletPatternData 资产开始编辑。", MessageType.Info);
                return;
            }

            m_LeftScroll = EditorGUILayout.BeginScrollView(m_LeftScroll);

            Undo.RecordObject(m_Target, "Edit Bullet Pattern");
            EditorGUI.BeginChangeCheck();

            EditorGUILayout.LabelField("整体节奏", EditorStyles.boldLabel);
            m_Target.delay = Mathf.Max(0f, EditorGUILayout.FloatField("首发延时（秒）", m_Target.delay));
            m_Target.fireRate = EditorGUILayout.FloatField(new GUIContent("每秒波数", "非正数表示每帧一波"), m_Target.fireRate);
            m_Target.waveCount = Mathf.Max(1, EditorGUILayout.IntField("总波次", m_Target.waveCount));
            m_Target.loop = EditorGUILayout.Toggle("循环发射", m_Target.loop);
            if (m_Target.loop)
                EditorGUILayout.HelpBox("Timeline 中循环到片段结束。未使用 Timeline 的做梦人会持续播放当前模板，不切到下一项。", MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"弹幕图层（{m_Target.layers.Count} 层）", EditorStyles.boldLabel);

            int removeIndex = -1;
            for (int i = 0; i < m_Target.layers.Count; i++)
            {
                DrawLayer(i, ref removeIndex);
            }
            if (removeIndex >= 0)
            {
                m_Target.layers.RemoveAt(removeIndex);
                GUI.changed = true;
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("+ 添加图层"))
            {
                m_Target.layers.Add(new EmitLayer { layerName = "Layer " + (m_Target.layers.Count + 1) });
                GUI.changed = true;
            }

            if (GUILayout.Button("+ 预警攻击"))
            {
                m_Target.layers.Add(new EmitLayer
                {
                    layerName = "预警攻击", layerType = EmitLayerType.WarningAttack
                });
                GUI.changed = true;
            }

            if (EditorGUI.EndChangeCheck()) EditorUtility.SetDirty(m_Target);
            EditorGUILayout.EndScrollView();
        }

        private void DrawBulletSource(EmitLayer layer)
        {
            var options = BulletConfigDatabase.AllOrdered;
            if (m_BulletIds == null || m_BulletIds.Length != options.Count + 1)
            {
                m_BulletOptions = new string[options.Count + 1];
                m_BulletIds = new int[m_BulletOptions.Length];
                m_BulletOptions[0] = "使用预制体";
                for (int i = 0; i < options.Count; i++)
                {
                    var item = options[i];
                    m_BulletOptions[i + 1] = $"{item.id}  ·  {item.bulletName}";
                    m_BulletIds[i + 1] = item.id;
                }
            }
            layer.bulletId = EditorGUILayout.IntPopup("子弹配置", layer.bulletId, m_BulletOptions, m_BulletIds);
            if (layer.bulletId == 0)
            {
                layer.bulletPrefab = (IBullet)EditorGUILayout.ObjectField("子弹预制体", layer.bulletPrefab, typeof(IBullet), false);
                if (layer.bulletPrefab == null)
                    EditorGUILayout.HelpBox("当前仅预览几何图案。请选择子弹配置或已注册的预制体，才能在对局中发射。", MessageType.Warning);
            }
            else if (System.Array.IndexOf(m_BulletIds, layer.bulletId) < 0)
                EditorGUILayout.HelpBox($"未找到配置 {layer.bulletId}，请重新选择。", MessageType.Warning);
            layer.speedOverride = EditorGUILayout.FloatField(new GUIContent("速度覆盖", "<=0 使用子弹自身速度"), layer.speedOverride);
            layer.lifetime = Mathf.Max(0f, EditorGUILayout.FloatField(new GUIContent("存续时长（秒）", "0 使用原回收规则"), layer.lifetime));
        }

        private static BulletConfig RollConfig(EmitLayer layer)
        {
            if (layer == null || layer.IsWarning || layer.bulletId <= 0) return null;
            var config = BulletConfigDatabase.Get(layer.bulletId);
            return config?.moveType == BulletMoveType.ParabolicRoll ? config : null;
        }

        private static void DrawRoll(EmitLayer layer)
        {
            EditorGUILayout.LabelField("抛射与滚动", EditorStyles.miniBoldLabel);
            layer.flightTime = Mathf.Clamp(EditorGUILayout.FloatField("飞行时长（秒）", layer.flightTime), .1f, DreamNet.BattleFrame.MaxAreaDuration);
            layer.arcHeight = Mathf.Max(0f, EditorGUILayout.FloatField("抛物线高度", layer.arcHeight));
            layer.rollRadius = Mathf.Clamp(EditorGUILayout.FloatField("滚石半径", layer.rollRadius), .1f, DreamNet.BattleFrame.MaxAreaRadius);
            layer.landingDamage = Mathf.Max(0, EditorGUILayout.IntField("落地伤害", layer.landingDamage));
            layer.showLandingWarning = EditorGUILayout.Toggle("显示落点预警", layer.showLandingWarning);
            layer.sidePush = EditorGUILayout.Toggle("侧推玩家", layer.sidePush);
            using (new EditorGUI.DisabledScope(!layer.sidePush))
                layer.pushClearance = Mathf.Max(0f, EditorGUILayout.FloatField("侧推额外间距", layer.pushClearance));
            layer.shatterAtEdge = EditorGUILayout.Toggle("边缘破碎", layer.shatterAtEdge);
            EditorGUILayout.HelpBox("选择「每位存活玩家」和 Single 可从发射器向每人投一颗。速度覆盖控制落地后的滚速，无需另加预警攻击层。", MessageType.Info);
        }

        private static GameObject EffectSlot(string title, GameObject effect)
        {
            var value = (GameObject)EditorGUILayout.ObjectField(title, effect, typeof(GameObject), false);
            if (value != null && !PatternEffects.IsVisual(value))
                EditorGUILayout.HelpBox("仅支持纯表现 Prefab。带脚本、碰撞体或其他对局组件的对象不会实例化。", MessageType.Warning);
            return value;
        }

        private static Rect DrawBounds(string title, Rect bounds)
        {
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            var center = EditorGUILayout.Vector2Field("中心（X / Z）", bounds.center);
            var size = Vector2.Max(Vector2.zero, EditorGUILayout.Vector2Field("宽 / 深", bounds.size));
            return new Rect(center - size * 0.5f, size);
        }

        private static void DrawWarning(EmitLayer layer)
        {
            layer.warningAnchor = (WarningAnchor)EditorGUILayout.EnumPopup("位置锚点", layer.warningAnchor);
            if (layer.warningAnchor == WarningAnchor.Fixed)
            {
                layer.relativeToEmitter = EditorGUILayout.Toggle("相对发射器", layer.relativeToEmitter);
                layer.fixedPosition = EditorGUILayout.Vector3Field(layer.relativeToEmitter ? "固定位置（局部）" : "固定位置（世界）", layer.fixedPosition);
            }
            else if (layer.warningAnchor == WarningAnchor.Random)
            {
                layer.useMapBounds = EditorGUILayout.Toggle("优先使用地图边界", layer.useMapBounds);
                layer.randomBounds = DrawBounds(layer.useMapBounds ? "无地图边界时使用（世界）" : "随机范围（世界）", layer.randomBounds);
            }
            layer.originOffset = EditorGUILayout.Vector3Field("锚点偏移（局部）", layer.originOffset);
            layer.randomOffsetRadius = Mathf.Max(0f, EditorGUILayout.FloatField(new GUIContent("随机偏移半径", "每次出现时在 XZ 圆盘内随机偏移，0 表示不偏移。"), layer.randomOffsetRadius));
            WarningRangeTemplateEditor.DrawSlot(layer);
            layer.warningSeconds = Mathf.Clamp(EditorGUILayout.FloatField("预警时长（秒）", layer.warningSeconds), 0.1f, DreamNet.BattleFrame.MaxAreaDuration);
            layer.areaDamage = Mathf.Max(0, EditorGUILayout.IntField("范围伤害", layer.areaDamage));
            layer.warningCount = Mathf.Clamp(EditorGUILayout.IntField("每波预警攻击个数", layer.warningCount), 1, EmitLayer.MaxWarningsPerWave);
            using (new EditorGUI.DisabledScope(layer.WarningCount == 1))
                layer.warningInterval = Mathf.Max(0f, EditorGUILayout.FloatField("多预警间隔（秒）", layer.warningInterval));
            layer.warningEffect = EffectSlot("预警特效", layer.warningEffect);
            layer.impactEffect = EffectSlot("生效特效", layer.impactEffect);
            string timing = layer.WarningCount > 1 ? $"末次在本波第 {(layer.WarningCount - 1) * layer.warningInterval:0.###} 秒出现。" : "";
            EditorGUILayout.HelpBox((layer.UsesPlayers ? "每位存活玩家各一组。每次出现时锁定当前位置，同一次重叠只结算一次。" : "每次出现后落点固定。") + timing + "特效留空时保留基础提示。更换特效后，点击上方「保存」登记联机特效。", MessageType.Info);
            if (layer.WarningCount > DreamNet.BattleFrame.MaxAreas && layer.warningInterval == 0f)
                EditorGUILayout.HelpBox($"场上最多同时显示 {DreamNet.BattleFrame.MaxAreas} 个预警，超出的不结算。", MessageType.Warning);
        }

        private void DrawLayer(int index, ref int removeIndex)
        {
            EmitLayer layer = m_Target.layers[index];

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            {
                EditorGUILayout.BeginHorizontal();
                layer.layerName = EditorGUILayout.TextField(layer.layerName);
                if (GUILayout.Button("×", GUILayout.Width(22)))
                {
                    removeIndex = index;
                }
                EditorGUILayout.EndHorizontal();

                layer.layerType = (EmitLayerType)EditorGUILayout.EnumPopup("图层类型", layer.layerType);
                layer.belong = EditorGUILayout.IntSlider(new GUIContent("归属阵营", "0 中立，1 天使，2 恶魔。做梦人始终为中立，玩家跟随本人。"), layer.belong, 0, 2);
                if (layer.IsWarning)
                {
                    DrawWarning(layer);
                    EditorGUILayout.EndVertical();
                    return;
                }

                layer.shape = (EmitShape)EditorGUILayout.EnumPopup("形状", layer.shape);
                layer.anchor = (EmitAnchor)EditorGUILayout.EnumPopup("位置锚点", layer.anchor);
                layer.originOffset = EditorGUILayout.Vector3Field("锚点偏移", layer.originOffset);
                DrawBulletSource(layer);
                var config = layer.bulletId > 0 ? BulletConfigDatabase.Get(layer.bulletId) : null;
                if (config?.isPhysical == true)
                    layer.interactWithGround = EditorGUILayout.Toggle("与地面交互", layer.interactWithGround);
                if (config?.moveType == BulletMoveType.ParabolicRoll) DrawRoll(layer);
                switch (layer.shape)
                {
                    case EmitShape.Ring:
                        layer.count = EditorGUILayout.IntField("子弹数量", layer.count);
                        break;
                    case EmitShape.Fan:
                        layer.count = EditorGUILayout.IntField("子弹数量", layer.count);
                        layer.angleRange = EditorGUILayout.FloatField(new GUIContent("扇形张角"), layer.angleRange);
                        break;
                    case EmitShape.Line:
                        layer.count = EditorGUILayout.IntField("子弹数量", layer.count);
                        layer.spacing = EditorGUILayout.FloatField(new GUIContent("间距"), layer.spacing);
                        break;
                    case EmitShape.Grid:
                        layer.rows = EditorGUILayout.IntField("行数 (rows)", layer.rows);
                        layer.cols = EditorGUILayout.IntField("列数 (cols)", layer.cols);
                        layer.spacing = EditorGUILayout.FloatField(new GUIContent("间距"), layer.spacing);
                        break;
                }

                EditorGUILayout.LabelField("发射点 / 方向", EditorStyles.miniBoldLabel);
                layer.radius = EditorGUILayout.FloatField(new GUIContent("出生点外扩"), layer.radius);
                layer.baseAngle = EditorGUILayout.FloatField(new GUIContent("基础角度"), layer.baseAngle);
                layer.spinPerWave = EditorGUILayout.FloatField(new GUIContent("每波旋转", "做旋转/螺旋弹幕"), layer.spinPerWave);
            }
            EditorGUILayout.EndVertical();
        }

        // ---------------- 右侧预览面板 ----------------
        private void DrawPreviewPanel()
        {
            EditorGUILayout.LabelField("预览", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            m_PreviewScale = EditorGUILayout.Slider("缩放", m_PreviewScale, 4f, 80f);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            int maxWave = m_Target != null ? Mathf.Max(0, m_Target.waveCount - 1) : 0;
            m_PreviewWave = EditorGUILayout.IntSlider("预览波次", Mathf.Clamp(m_PreviewWave, 0, maxWave), 0, maxWave);
            m_ShowDirections = EditorGUILayout.ToggleLeft("显示方向", m_ShowDirections, GUILayout.Width(90));
            EditorGUILayout.EndHorizontal();

            if (m_Target != null && m_Target.UsesPlayers)
                m_PlayerXZ = EditorGUILayout.Vector2Field("模拟玩家（X / Z）", m_PlayerXZ);
            if (m_Target != null)
            {
                bool useMap = false, randomized = false, hasRoll = false;
                float end = 0f;
                foreach (var layer in m_Target.layers)
                {
                    if (layer == null) continue;
                    if (layer.IsWarning)
                    {
                        useMap |= layer.warningAnchor == WarningAnchor.Random && layer.useMapBounds;
                        randomized |= layer.randomOffsetRadius > 0f || layer.warningAnchor == WarningAnchor.Random;
                        end = Mathf.Max(end, (layer.WarningCount - 1) * layer.warningInterval + layer.warningSeconds);
                    }
                    else if (layer.UsesPlayers && RollConfig(layer) != null)
                    {
                        hasRoll = true;
                        useMap |= layer.shatterAtEdge;
                        end = Mathf.Max(end, layer.flightTime + 1f);
                    }
                }
                if (useMap) m_Field = DrawBounds("模拟场地（默认黑白块）", m_Field);
                if (randomized && GUILayout.Button("重新随机落点")) m_Seed++;
                if (end > 0f)
                {
                    m_Progress = EditorGUILayout.Slider("波内时间（秒）", m_Progress * end, 0f, end) / end;
                    m_PreviewTime = m_Progress * end;
                }
                if (hasRoll) EditorGUILayout.LabelField("白圈：滚石俯视投影   金圈：落点预警（预览至落地后 1 秒）", EditorStyles.miniLabel);
            }

            Rect canvas = GUILayoutUtility.GetRect(100, 4000, 200, 4000);
            EditorGUI.DrawRect(canvas, new Color(0.12f, 0.12f, 0.14f, 1f));

            if (m_Target == null)
            {
                return;
            }

            DrawGrid(canvas);
            DrawShotsPreview(canvas);

            // 发射器中心
            Vector2 center = new Vector2(canvas.center.x, canvas.center.y);
            EditorGUI.DrawRect(new Rect(center.x - 3, center.y - 3, 6, 6), Color.yellow);
        }

        private void DrawGrid(Rect canvas)
        {
            Handles.BeginGUI();
            Handles.color = new Color(1, 1, 1, 0.06f);
            Vector2 center = canvas.center;
            float step = m_PreviewScale;
            for (float x = center.x; x < canvas.xMax; x += step)
            {
                Handles.DrawLine(new Vector3(x, canvas.yMin), new Vector3(x, canvas.yMax));
            }
            for (float x = center.x; x > canvas.xMin; x -= step)
            {
                Handles.DrawLine(new Vector3(x, canvas.yMin), new Vector3(x, canvas.yMax));
            }
            for (float y = center.y; y < canvas.yMax; y += step)
            {
                Handles.DrawLine(new Vector3(canvas.xMin, y), new Vector3(canvas.xMax, y));
            }
            for (float y = center.y; y > canvas.yMin; y -= step)
            {
                Handles.DrawLine(new Vector3(canvas.xMin, y), new Vector3(canvas.xMax, y));
            }
            Handles.EndGUI();
        }

        // GenerateWave 的逐人出生点在抛滚模式下是锁定的落点，起点为发射器。
        private void DrawRollPreview(BulletShot shot, BulletConfig config, Vector2 center)
        {
            var layer = shot.layer;
            if (layer.lifetime > 0f && m_PreviewTime >= layer.lifetime) return;
            float t = Mathf.Clamp01(m_PreviewTime / Mathf.Max(0.1f, layer.flightTime));
            Vector2 target = new Vector2(shot.position.x, shot.position.z);
            Vector2 direction = target.sqrMagnitude > 0.0001f ? target.normalized : new Vector2(shot.direction.x, shot.direction.z);
            float speed = layer.speedOverride > 0f ? layer.speedOverride : config.speed;
            Vector2 point = target * t + direction * (speed * Mathf.Max(0f, m_PreviewTime - layer.flightTime));
            if (t >= 1f && layer.shatterAtEdge && !m_Field.Contains(point)) return;

            Vector2 landing = WorldToCanvas(shot.position, center);
            Vector2 ball = WorldToCanvas(new Vector3(point.x, 0f, point.y), center);
            float radius = layer.rollRadius * m_PreviewScale;
            using (new Handles.DrawingScope(Color.white))
            {
                if (m_ShowDirections)
                {
                    Handles.color = new Color(0.3f, 0.8f, 1f, 0.8f);
                    Handles.DrawLine(center, landing);
                    Vector2 from = t < 1f ? landing : ball;
                    Handles.DrawLine(from, from + new Vector2(direction.x, -direction.y) * m_PreviewScale);
                }
                if (t < 1f && layer.showLandingWarning)
                {
                    Handles.color = new Color(1f, 0.85f, 0.34f);
                    Handles.DrawWireDisc(landing, Vector3.forward, radius);
                    Handles.DrawWireDisc(landing, Vector3.forward, radius * t);
                }
                Handles.color = Color.white;
                Handles.DrawWireDisc(ball, Vector3.forward, radius);
                if (t < 1f)
                    GUI.Label(new Rect(ball.x + radius + 3f, ball.y - 9f, 110f, 18f), $"弧高 +{4f * layer.arcHeight * t * (1f - t):0.##}", EditorStyles.whiteMiniLabel);
            }
        }

        private void DrawShotsPreview(Rect canvas)
        {
            m_PreviewShots.Clear();
            m_PreviewAreas.Clear();
            m_Targets[0] = new Vector3(m_PlayerXZ.x, 0f, m_PlayerXZ.y);
            m_Target.GenerateWave(Vector3.zero, Quaternion.identity, m_PreviewWave, m_Targets, m_PreviewShots, m_PreviewAreas, m_Seed, m_Field);
            Vector2 center = canvas.center;
            int visible = 0;
            if (Event.current.type == EventType.Repaint)
            {
                Handles.BeginGUI();
                GUI.BeginGroup(canvas);
                foreach (var area in m_PreviewAreas)
                {
                    float impact = area.StartDelay + area.WarningSeconds;
                    if (m_PreviewTime < area.StartDelay || m_PreviewTime > impact + 0.25f) continue;
                    visible++;
                    Vector2 at = WorldToCanvas(area.Center, center) - canvas.position;
                    WarningRangeTemplateEditor.Outline(area.Range, at, m_PreviewScale, 1f, new Color(1f, 0.33f, 0.18f));
                    float fill = Mathf.Lerp(0.04f, 1f, Mathf.InverseLerp(area.StartDelay, impact, m_PreviewTime));
                    WarningRangeTemplateEditor.Outline(area.Range, at, m_PreviewScale, fill,
                        m_PreviewTime >= impact ? Color.white : new Color(1f, 0.85f, 0.34f));
                }
                Vector2 localCenter = center - canvas.position;
                Handles.color = new Color(0.3f, 0.8f, 1f, 0.8f);
                foreach (BulletShot shot in m_PreviewShots)
                {
                    var roll = shot.layer.UsesPlayers ? RollConfig(shot.layer) : null;
                    if (roll != null)
                    {
                        DrawRollPreview(shot, roll, localCenter);
                        continue;
                    }
                    Vector2 p = WorldToCanvas(shot.position, localCenter);
                    if (m_ShowDirections)
                    {
                        Vector3 d = shot.direction.normalized;
                        Handles.DrawLine(p, p + new Vector2(d.x, -d.z) * (m_PreviewScale * 0.7f));
                    }
                    EditorGUI.DrawRect(new Rect(p.x - 3, p.y - 3, 6, 6), new Color(1f, 0.4f, 0.4f, 1f));
                }
                if (m_Target.UsesPlayers)
                {
                    Vector2 at = WorldToCanvas(m_Targets[0], localCenter);
                    EditorGUI.DrawRect(new Rect(at.x - 4, at.y - 4, 8, 8), new Color(0.3f, 1f, 0.82f));
                }
                GUI.EndGroup();
                Handles.EndGUI();
            }

            string legend = m_Target.UsesPlayers ? "黄：发射器   绿：模拟玩家" : "黄：发射器";
            if (m_PreviewAreas.Count > 0) legend += "   红：范围   金：预警进度";
            EditorGUI.LabelField(new Rect(canvas.x + 6, canvas.y + 4, canvas.width - 12, 18), legend, EditorStyles.whiteMiniLabel);
            EditorGUI.LabelField(new Rect(canvas.x + 6, canvas.yMax - 20, canvas.width - 12, 18),
                $"本波：{m_PreviewShots.Count} 颗子弹   预警攻击：当前 {visible} / 共 {m_PreviewAreas.Count}", EditorStyles.whiteMiniLabel);
        }

        /// <summary>世界坐标(XZ 平面) -> 画布像素坐标：X 向右，Z 向上。</summary>
        private Vector2 WorldToCanvas(Vector3 world, Vector2 center)
        {
            return center + new Vector2(world.x, -world.z) * m_PreviewScale;
        }

        // ---------------- 资产读写 ----------------
        private void CreateNewAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "新建弹幕数据", "BulletPattern", "asset", "选择保存位置");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var data = ScriptableObject.CreateInstance<BulletPatternData>();
            data.layers.Add(new EmitLayer { layerName = "Layer 1" });
            AssetDatabase.CreateAsset(data, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            m_Target = data;
            Selection.activeObject = data;
        }

        private void Save()
        {
            if (m_Target == null)
            {
                return;
            }
            RegisterEffects(m_Target);
            if (m_Target.layers != null)
                foreach (var layer in m_Target.layers)
                    if (layer != null && layer.IsWarning && layer.rangeTemplate != null)
                        AssetDatabase.SaveAssetIfDirty(layer.rangeTemplate);
            EditorUtility.SetDirty(m_Target);
            AssetDatabase.SaveAssetIfDirty(m_Target);
            ShowNotification(new GUIContent("已保存"));
        }

        internal static void RegisterEffects(BulletPatternData data)
        {
            if (data == null || data.layers == null) return;
            PatternEffects library = null;
            bool changed = false;
            foreach (var layer in data.layers)
            {
                if (layer == null || !layer.IsWarning || (layer.warningEffect == null && layer.impactEffect == null)) continue;
                if (library == null) library = Resources.Load<PatternEffects>(PatternEffects.ResourcePath);
                if (library == null)
                {
                    Debug.LogError("[Bullet Pattern] 缺少联机特效表 Resources/Config/PatternEffects，无法登记预警特效。", data);
                    return;
                }
                changed |= library.Include(layer.warningEffect);
                changed |= library.Include(layer.impactEffect);
            }
            if (!changed) return;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
        }
    }
}
#endif
