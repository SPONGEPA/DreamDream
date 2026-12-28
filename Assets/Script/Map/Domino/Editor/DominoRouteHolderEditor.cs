#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// <see cref="DominoRouteHolder"/> 的可视化路线编辑器（策划案 §11.1 的实时校验要求）。
    ///
    /// Inspector：每条路线的反解结论（几张牌、g 多少、可行/报红）+ 路线增删改按钮。
    /// Scene View：直接用鼠标摆路径，不用填数字——
    ///   * 拖拐点球：在桌面平面上自由移动（运行时骨牌一律摆在桌面高度，所以 Y 锁死）
    ///   * Ctrl + 左键点地面：在最近的那一段上插入一个新拐点
    ///   * Shift + 左键点拐点：删掉这个拐点
    ///   * 线段中点的小圆点：点一下就地插点
    ///   * 台座本体也是可拖的手柄
    /// 所有改动都走 Undo，路径实时重新反解，改完立刻看到牌数和可行性。
    /// </summary>
    [CustomEditor(typeof(DominoRouteHolder))]
    public class DominoRouteHolderEditor : Editor
    {
        private const string PrefSnapOn = "DominoRouteEditor.SnapOn";
        private const string PrefSnapSize = "DominoRouteEditor.SnapSize";
        private const string PrefEditing = "DominoRouteEditor.Editing";

        /// <summary>拾取半径（屏幕像素）。</summary>
        private const float PickRadius = 16f;

        /// <summary>点击离路线多远就算「不在这条路线上」，此时新点追加到末尾。</summary>
        private const float SegmentPickRadius = 60f;

        private static readonly Color ColorActive = new Color(0.30f, 0.95f, 0.45f);
        private static readonly Color ColorIdle = new Color(0.45f, 0.60f, 0.75f, 0.55f);
        private static readonly Color ColorBad = new Color(0.95f, 0.25f, 0.25f);
        private static readonly Color ColorInsert = new Color(0.35f, 0.85f, 1f);
        private static readonly Color ColorLocked = new Color(1f, 0.85f, 0.25f);

        private int _activeRoute;
        private bool _editing;
        private bool _snapOn;
        private float _snapSize;
        private Rect _overlayRect;
        private GUIStyle _labelStyle;

        /// <summary>每条路线的反解结果缓存。反解含 60 次二分，不能每个 GUI 事件都重算三遍。</summary>
        private readonly List<DominoRoutePlan> _plans = new List<DominoRoutePlan>();

        private void OnEnable()
        {
            _editing = EditorPrefs.GetBool(PrefEditing, true);
            _snapOn = EditorPrefs.GetBool(PrefSnapOn, false);
            _snapSize = EditorPrefs.GetFloat(PrefSnapSize, 0.5f);
            SceneView.duringSceneGui += DuringSceneGui;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DuringSceneGui;
        }

        // ── Inspector ────────────────────────────────────────────────────

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            DominoRouteHolder holder = (DominoRouteHolder)target;
            if (holder.routes == null) holder.routes = new List<DominoRoute>();
            ClampActiveIndex(holder);
            RefreshPlans(holder);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("场景可视化编辑", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            _editing = EditorGUILayout.ToggleLeft("在 Scene View 里用鼠标编辑路线", _editing);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetBool(PrefEditing, _editing);
                SceneView.RepaintAll();
            }

            if (holder.routes.Count > 0)
            {
                EditorGUI.BeginChangeCheck();
                _activeRoute = EditorGUILayout.Popup("当前编辑的路线", _activeRoute, RouteNames(holder));
                if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            }

            EditorGUILayout.HelpBox(
                "Ctrl + 左键点地面 = 在最近的线段上插入拐点\n" +
                "Shift + 左键点拐点 = 删除该拐点\n" +
                "拖拐点球 = 在桌面平面上移动（Y 由桌面决定，故锁死）",
                MessageType.None);

            DrawRouteOps(holder);
            DrawAssetOps(holder);
            DrawValidation(holder);
        }

        /// <summary>
        /// 阵型资产读写。这是「编辑好的路线怎么生效」的唯一正式出口：
        /// <c>MapSceneBuilder</c> 开局会清掉场景所有根物体，Holder 活不到 OnMapBegin，
        /// 所以必须把结果烘进 Resources 下的资产，运行时才读得到。
        /// </summary>
        private void DrawAssetOps(DominoRouteHolder holder)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("阵型资产（运行时读的是这个）", EditorStyles.boldLabel);

            if (holder.routeAsset == null)
            {
                EditorGUILayout.HelpBox(
                    $"还没关联阵型资产。运行时会去 Resources/{DominoRouteAsset.DefaultResourcePath} 找，" +
                    "找不到就退回代码生成的默认三条路线——也就是你画的东西不会生效。",
                    MessageType.Warning);

                if (GUILayout.Button("新建 / 关联默认阵型资产并保存当前路线"))
                {
                    Undo.RecordObject(holder, "Link Domino Route Asset");
                    holder.routeAsset = LoadOrCreateDefaultAsset();
                    SaveToAsset(holder);
                }

                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("保存到资产")) SaveToAsset(holder);
                if (GUILayout.Button("从资产载入")) LoadFromAsset(holder);
            }

            string path = AssetDatabase.GetAssetPath(holder.routeAsset);
            string expected = $"Assets/Resources/{DominoRouteAsset.DefaultResourcePath}.asset";
            EditorGUILayout.HelpBox(
                path == expected
                    ? $"已就位：{path}\n运行时会自动加载这份资产。"
                    : $"资产在 {path}，但运行时只会自动加载 {expected}。\n" +
                      "把资产挪到那个路径，否则你画的阵型不会生效。",
                path == expected ? MessageType.Info : MessageType.Warning);
        }

        private void SaveToAsset(DominoRouteHolder holder)
        {
            if (holder.routeAsset == null) return;

            Undo.RecordObject(holder.routeAsset, "Save Domino Routes");
            holder.WriteToAsset(holder.routeAsset);
            EditorUtility.SetDirty(holder.routeAsset);
            EditorUtility.SetDirty(holder);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DominoRoute] 已保存 {holder.routeAsset.routes.Count} 条路线到 " +
                      $"{AssetDatabase.GetAssetPath(holder.routeAsset)}");
        }

        private void LoadFromAsset(DominoRouteHolder holder)
        {
            if (holder.routeAsset == null) return;

            Undo.RecordObject(holder, "Load Domino Routes");
            holder.ReadFromAsset(holder.routeAsset);
            ClampActiveIndex(holder);
            RefreshPlans(holder);
            Touch(holder);
        }

        private static DominoRouteAsset LoadOrCreateDefaultAsset()
        {
            string path = $"Assets/Resources/{DominoRouteAsset.DefaultResourcePath}.asset";
            DominoRouteAsset existing = AssetDatabase.LoadAssetAtPath<DominoRouteAsset>(path);
            if (existing != null) return existing;

            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/Resources/Config");

            DominoRouteAsset asset = CreateInstance<DominoRouteAsset>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DominoRoute] 已新建阵型资产：{path}");
            return asset;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;

            int slash = folder.LastIndexOf('/');
            AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
        }

        /// <summary>
        /// 在场景里放一个临时的阵型编辑对象。它只是编辑用的画板，
        /// 画完点「保存到资产」就能删掉——运行时靠资产重现，不需要这个物体存在。
        /// </summary>
        [MenuItem("Tools/多米诺/新建阵型编辑对象")]
        private static void CreateEditingHolder()
        {
            GameObject go = new GameObject("DominoRouteEditor");
            DominoRouteHolder holder = go.AddComponent<DominoRouteHolder>();
            holder.routeAsset = LoadOrCreateDefaultAsset();

            if (holder.routeAsset.HasRoutes)
            {
                holder.ReadFromAsset(holder.routeAsset);
            }
            else
            {
                holder.routes = ToLocal(holder, DominoRouteFactory.BuildDefault(
                    holder.WorldStartPedestal, holder.WorldFinalPedestal, 3));
                holder.WriteToAsset(holder.routeAsset);
                EditorUtility.SetDirty(holder.routeAsset);
                AssetDatabase.SaveAssets();
            }

            Undo.RegisterCreatedObjectUndo(go, "Create Domino Route Editor");
            Selection.activeGameObject = go;
            SceneView.FrameLastActiveSceneView();
        }

        private void DrawRouteOps(DominoRouteHolder holder)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("路线操作", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("新建直线路线"))
                {
                    Undo.RecordObject(holder, "Add Domino Route");
                    holder.routes.Add(NewStraightRoute(holder));
                    _activeRoute = holder.routes.Count - 1;
                    Touch(holder);
                }

                using (new EditorGUI.DisabledScope(!HasActive(holder)))
                {
                    if (GUILayout.Button("复制当前"))
                    {
                        Undo.RecordObject(holder, "Duplicate Domino Route");
                        DominoRoute copy = holder.routes[_activeRoute].Clone();
                        copy.routeName += "_Copy";
                        holder.routes.Insert(_activeRoute + 1, copy);
                        _activeRoute++;
                        Touch(holder);
                    }

                    if (GUILayout.Button("删除当前"))
                    {
                        Undo.RecordObject(holder, "Delete Domino Route");
                        holder.routes.RemoveAt(_activeRoute);
                        ClampActiveIndex(holder);
                        Touch(holder);
                    }
                }
            }

            using (new EditorGUI.DisabledScope(!HasActive(holder)))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("反转方向"))
                {
                    Undo.RecordObject(holder, "Reverse Domino Route");
                    holder.routes[_activeRoute].waypoints.Reverse();
                    Touch(holder);
                }

                if (GUILayout.Button("只保留首末点"))
                {
                    Undo.RecordObject(holder, "Clear Domino Waypoints");
                    List<Vector3> points = holder.routes[_activeRoute].waypoints;
                    if (points.Count > 2) points.RemoveRange(1, points.Count - 2);
                    Touch(holder);
                }
            }

            if (GUILayout.Button("用起点/终点台座重建三条默认路线"))
            {
                Undo.RecordObject(holder, "Rebuild Domino Routes");
                holder.routes = ToLocal(holder, DominoRouteFactory.BuildDefault(
                    holder.WorldStartPedestal, holder.WorldFinalPedestal, 3));
                ClampActiveIndex(holder);
                Touch(holder);
            }
        }

        private void DrawValidation(DominoRouteHolder holder)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("路线反解校验", EditorStyles.boldLabel);

            if (holder.routes.Count == 0)
            {
                EditorGUILayout.HelpBox("还没有配置任何路线。运行时会自动生成三条默认路线。", MessageType.Info);
                return;
            }

            for (int i = 0; i < holder.routes.Count; i++)
            {
                DominoRoute route = holder.routes[i];
                if (route == null)
                {
                    EditorGUILayout.HelpBox($"第 {i} 条路线为空。", MessageType.Error);
                    continue;
                }

                if (!route.IsValid)
                {
                    EditorGUILayout.HelpBox($"{route.routeName}：至少需要两个拐点。", MessageType.Error);
                    continue;
                }

                DominoRoutePlan plan = PlanOf(i);
                if (plan == null) continue;

                string mark = i == _activeRoute ? "▶ " : "";
                string title = $"{mark}{route.routeName}　长度 {plan.routeLength:F1}";
                if (plan.feasible)
                {
                    EditorGUILayout.HelpBox(
                        $"{title}\n可行：{plan.SlotCount} 张牌，g = {plan.growth:F3}\n{plan.message}",
                        MessageType.Info);
                }
                else
                {
                    EditorGUILayout.HelpBox($"{title}\n不可行：{plan.message}", MessageType.Error);
                }

                if (!holder.alignEndpointsToPedestals) DrawEndpointWarning(holder, route);
            }
        }

        /// <summary>
        /// 关掉自动吸附时，首末点画歪就会让链条永远连不上，而运行时不会报任何错，
        /// 所以这里必须在编辑器里提前喊出来。
        /// </summary>
        private static void DrawEndpointWarning(DominoRouteHolder holder, DominoRoute route)
        {
            DominoRoute world = route.ToWorld(holder.transform);
            float head = Vector3.Distance(world.StartPoint, holder.WorldStartPedestal);
            float tail = Vector3.Distance(world.EndPoint, holder.WorldFinalPedestal);
            if (head < 0.5f && tail < 0.5f) return;

            EditorGUILayout.HelpBox(
                $"{route.routeName}：首点离起始台座 {head:F1}、末点离最终台座 {tail:F1}。" +
                "端点没对上台座时末牌推不到最终牌，建议勾上 alignEndpointsToPedestals。",
                MessageType.Warning);
        }

        // ── Scene View ───────────────────────────────────────────────────

        private void DuringSceneGui(SceneView view)
        {
            DominoRouteHolder holder = target as DominoRouteHolder;
            if (holder == null || holder.routes == null) return;
            ClampActiveIndex(holder);

            if (Event.current.type == EventType.Repaint || _plans.Count != holder.routes.Count)
            {
                RefreshPlans(holder);
            }

            DrawRoutePolylines(holder);
            DrawOverlay(holder);

            if (!_editing) return;

            DrawPedestalHandles(holder);

            DominoRoute route = HasActive(holder) ? holder.routes[_activeRoute] : null;
            if (route == null || !route.IsValid) return;

            // 手柄一律画在「解析后」的世界坐标上（含端点吸附与压平），
            // 这样手柄位置和绿线、和运行时铺出来的链条永远是同一套坐标。
            List<Vector3> world = holder.ResolveWorldRoute(route).waypoints;

            DrawWaypointHandles(holder, route, world);
            DrawInsertButtons(holder, route, world);
            HandleRawInput(holder, route, world);
        }

        private void DrawRoutePolylines(DominoRouteHolder holder)
        {
            for (int r = 0; r < holder.routes.Count; r++)
            {
                DominoRoute route = holder.routes[r];
                if (route == null || !route.IsValid) continue;

                DominoRoute world = holder.ResolveWorldRoute(route);
                bool active = r == _activeRoute;
                DominoRoutePlan plan = PlanOf(r);

                Handles.color = plan == null || plan.feasible ? (active ? ColorActive : ColorIdle) : ColorBad;
                Handles.DrawAAPolyLine(active ? 5f : 2f, world.waypoints.ToArray());
            }
        }

        private void DrawPedestalHandles(DominoRouteHolder holder)
        {
            Handles.color = ColorLocked;
            Vector3 start = MoveOnTable(holder.WorldStartPedestal, 0.6f, out bool startMoved);
            if (startMoved)
            {
                Undo.RecordObject(holder, "Move Start Pedestal");
                holder.startPedestal = holder.transform.InverseTransformPoint(start);
                Touch(holder);
            }

            Handles.color = ColorBad;
            Vector3 final = MoveOnTable(holder.WorldFinalPedestal, 1.2f, out bool finalMoved);
            if (finalMoved)
            {
                Undo.RecordObject(holder, "Move Final Pedestal");
                holder.finalPedestal = holder.transform.InverseTransformPoint(final);
                Touch(holder);
            }

            Label(holder.WorldStartPedestal, "起始台座");
            Label(holder.WorldFinalPedestal, "最终牌台座");
        }

        private void DrawWaypointHandles(DominoRouteHolder holder, DominoRoute route, List<Vector3> world)
        {
            int last = world.Count - 1;
            for (int i = 0; i < world.Count; i++)
            {
                // 开了端点吸附时首末点的值会被台座覆盖，拖它没有意义；
                // 台座本身已经有手柄了，这里直接不画，免得两个球叠在一起。
                if (holder.alignEndpointsToPedestals && (i == 0 || i == last)) continue;

                Handles.color = ColorActive;
                Vector3 moved = MoveOnTable(world[i], 0.11f, out bool changed);
                if (changed)
                {
                    Undo.RecordObject(holder, "Move Domino Waypoint");
                    route.waypoints[i] = holder.transform.InverseTransformPoint(moved);
                    Touch(holder);
                }

                Label(world[i], i.ToString());
            }
        }

        private void DrawInsertButtons(DominoRouteHolder holder, DominoRoute route, List<Vector3> world)
        {
            Handles.color = ColorInsert;
            for (int i = 1; i < world.Count; i++)
            {
                Vector3 mid = (world[i - 1] + world[i]) * 0.5f;
                float size = HandleUtility.GetHandleSize(mid) * 0.06f;

                if (!Handles.Button(mid, Quaternion.identity, size, size * 1.6f, Handles.DotHandleCap)) continue;

                Undo.RecordObject(holder, "Insert Domino Waypoint");
                route.waypoints.Insert(i, holder.transform.InverseTransformPoint(mid));
                Touch(holder);
                return; // 列表已变，本帧不再继续遍历。
            }
        }

        private void HandleRawInput(DominoRouteHolder holder, DominoRoute route, List<Vector3> world)
        {
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0) return;
            if (_overlayRect.Contains(e.mousePosition)) return;

            if (e.shift)
            {
                if (TryDeleteWaypoint(holder, route, world, e.mousePosition)) e.Use();
                return;
            }

            if (!e.control) return;

            Vector3 hit = PickTablePoint(holder, e.mousePosition);
            int index = NearestSegmentEnd(world, e.mousePosition);

            Undo.RecordObject(holder, "Add Domino Waypoint");
            route.waypoints.Insert(index, holder.transform.InverseTransformPoint(Snap(hit)));
            Touch(holder);
            e.Use();
        }

        private bool TryDeleteWaypoint(DominoRouteHolder holder, DominoRoute route,
            List<Vector3> world, Vector2 mouse)
        {
            if (route.waypoints.Count <= 2) return false;

            int best = -1;
            float bestDist = PickRadius;
            int last = world.Count - 1;
            for (int i = 0; i < world.Count; i++)
            {
                if (holder.alignEndpointsToPedestals && (i == 0 || i == last)) continue;

                float dist = Vector2.Distance(HandleUtility.WorldToGUIPoint(world[i]), mouse);
                if (dist >= bestDist) continue;
                bestDist = dist;
                best = i;
            }

            if (best < 0) return false;

            Undo.RecordObject(holder, "Delete Domino Waypoint");
            route.waypoints.RemoveAt(best);
            Touch(holder);
            return true;
        }

        /// <summary>
        /// 鼠标离哪一段最近，新点就插在那一段里（返回该段的末点下标 = 插入位置）。
        /// 点得离路线太远时插到末点之前，这样末点始终留在最终台座上。
        /// </summary>
        private static int NearestSegmentEnd(List<Vector3> world, Vector2 mouse)
        {
            int fallback = Mathf.Max(1, world.Count - 1);
            int best = -1;
            float bestDist = SegmentPickRadius;

            for (int i = 1; i < world.Count; i++)
            {
                Vector2 ga = HandleUtility.WorldToGUIPoint(world[i - 1]);
                Vector2 gb = HandleUtility.WorldToGUIPoint(world[i]);
                float dist = DistanceToSegment(mouse, ga, gb);
                if (dist >= bestDist) continue;
                bestDist = dist;
                best = i;
            }

            return best < 0 ? fallback : best;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);

            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>把屏幕点投到桌面水平面。运行时骨牌一律摆在桌面高度，所以不跟随地形起伏。</summary>
        private static Vector3 PickTablePoint(DominoRouteHolder holder, Vector2 mouse)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(mouse);
            Plane plane = new Plane(Vector3.up, new Vector3(0f, holder.WorldStartPedestal.y, 0f));
            return plane.Raycast(ray, out float distance) ? ray.GetPoint(distance) : holder.transform.position;
        }

        // ── Scene 内的 HUD ───────────────────────────────────────────────

        private void DrawOverlay(DominoRouteHolder holder)
        {
            Handles.BeginGUI();
            _overlayRect = new Rect(12f, 12f, 300f, holder.routes.Count > 0 ? 118f : 74f);
            GUILayout.BeginArea(_overlayRect, GUIContent.none, EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();
            _editing = GUILayout.Toggle(_editing, "编辑多米诺路线");
            if (EditorGUI.EndChangeCheck()) EditorPrefs.SetBool(PrefEditing, _editing);

            using (new GUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                _snapOn = GUILayout.Toggle(_snapOn, "网格吸附", GUILayout.Width(80f));
                _snapSize = EditorGUILayout.FloatField(_snapSize, GUILayout.Width(46f));
                if (EditorGUI.EndChangeCheck())
                {
                    _snapSize = Mathf.Max(0.05f, _snapSize);
                    EditorPrefs.SetBool(PrefSnapOn, _snapOn);
                    EditorPrefs.SetFloat(PrefSnapSize, _snapSize);
                }
            }

            if (holder.routes.Count > 0)
            {
                EditorGUI.BeginChangeCheck();
                _activeRoute = EditorGUILayout.Popup(_activeRoute, RouteNames(holder));
                if (EditorGUI.EndChangeCheck()) Repaint();

                DominoRoute route = holder.routes[_activeRoute];
                DominoRoutePlan plan = PlanOf(_activeRoute);
                if (route != null && plan != null)
                {
                    GUILayout.Label(plan.feasible
                        ? $"长 {plan.routeLength:F1}　{plan.SlotCount} 张牌　g={plan.growth:F3}"
                        : $"长 {plan.routeLength:F1}　不可行：{plan.message}");
                }
            }

            GUILayout.Label("Ctrl+点地面 加点　Shift+点球 删点", EditorStyles.miniLabel);
            GUILayout.EndArea();
            Handles.EndGUI();
        }

        // ── 工具 ─────────────────────────────────────────────────────────

        /// <summary>在桌面水平面上拖动一个点。运行时骨牌一律摆在桌面高度，所以 Y 不开放。</summary>
        private Vector3 MoveOnTable(Vector3 world, float sizeScale, out bool changed)
        {
            float size = HandleUtility.GetHandleSize(world) * sizeScale;
            Vector2 snap = _snapOn ? Vector2.one * _snapSize : Vector2.zero;

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.Slider2D(world, Vector3.up, Vector3.right, Vector3.forward,
                size, Handles.SphereHandleCap, snap);
            changed = EditorGUI.EndChangeCheck();
            if (!changed) return world;

            moved.y = world.y;
            return Snap(moved);
        }

        private Vector3 Snap(Vector3 world)
        {
            if (!_snapOn) return world;

            world.x = Mathf.Round(world.x / _snapSize) * _snapSize;
            world.z = Mathf.Round(world.z / _snapSize) * _snapSize;
            return world;
        }

        private void Label(Vector3 world, string text)
        {
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    normal = { textColor = Color.white },
                };
            }

            Handles.Label(world + Vector3.up * 0.6f, text, _labelStyle);
        }

        private bool HasActive(DominoRouteHolder holder)
            => holder.routes.Count > 0 && _activeRoute >= 0 && _activeRoute < holder.routes.Count
               && holder.routes[_activeRoute] != null;

        private void RefreshPlans(DominoRouteHolder holder)
        {
            _plans.Clear();
            foreach (DominoRoute route in holder.routes)
            {
                _plans.Add(route == null || !route.IsValid
                    ? null
                    : DominoRoutePlanner.Plan(holder.ResolveWorldRoute(route), holder.finalWeight));
            }
        }

        private DominoRoutePlan PlanOf(int index)
            => index >= 0 && index < _plans.Count ? _plans[index] : null;

        private void ClampActiveIndex(DominoRouteHolder holder)
            => _activeRoute = holder.routes.Count == 0
                ? 0
                : Mathf.Clamp(_activeRoute, 0, holder.routes.Count - 1);

        private static string[] RouteNames(DominoRouteHolder holder)
        {
            string[] names = new string[holder.routes.Count];
            for (int i = 0; i < names.Length; i++)
            {
                DominoRoute route = holder.routes[i];
                names[i] = route == null ? $"{i}: <空>" : $"{i}: {route.routeName}";
            }

            return names;
        }

        private static DominoRoute NewStraightRoute(DominoRouteHolder holder)
        {
            return new DominoRoute
            {
                routeName = $"Route{holder.routes.Count + 1}",
                waypoints = new List<Vector3> { holder.startPedestal, holder.finalPedestal },
            };
        }

        private static void Touch(DominoRouteHolder holder)
        {
            EditorUtility.SetDirty(holder);
            SceneView.RepaintAll();
        }

        private static List<DominoRoute> ToLocal(DominoRouteHolder holder, List<DominoRoute> worldRoutes)
        {
            List<DominoRoute> list = new List<DominoRoute>(worldRoutes.Count);
            foreach (DominoRoute route in worldRoutes)
            {
                DominoRoute local = route.Clone();
                for (int i = 0; i < local.waypoints.Count; i++)
                {
                    local.waypoints[i] = holder.transform.InverseTransformPoint(local.waypoints[i]);
                }

                list.Add(local);
            }

            return list;
        }
    }
}
#endif
