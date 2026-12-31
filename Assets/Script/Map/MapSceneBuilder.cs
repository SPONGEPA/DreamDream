using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Script.Map
{
    /// <summary>
    /// 优先启用 BattleState 中保存的场地，只补齐运行依赖。
    /// 没有对应场景实例的关卡仍支持 Resources 预制体和配置表白盒。
    /// </summary>
    public static class MapSceneBuilder
    {
        private static Font _uiFont;

        /// <summary>
        /// 选中本局场地，保留场景里的实例和手工编辑。
        /// 必须在 <c>DreamDreamGame.Begin()</c> 之前调用，
        /// 因为 MapBegin / PlayerInfoUIBegin 会立刻去 Find 这些物体。
        /// </summary>
        /// <param name="config">地图配置，为 null 时不做任何事</param>
        public static void Build(MapConfig config)
        {
            if (config == null)
            {
                Debug.LogError("[MapSceneBuilder] 地图配置为空，无法生成场地。");
                return;
            }

            var online = DreamDreamGame.Active?.Online;
            MapArenaConfig arena = config.arena ?? new MapArenaConfig();
            if (online != null)
            {
                arena = JsonUtility.FromJson<MapArenaConfig>(JsonUtility.ToJson(arena));
                arena.playerNum = online.Players.Count;
                arena.buildDifficultyButtons = false;
            }

            BuildEnvironment(arena);
            // 先互斥切图，再让旧流程查找摄像机、碰撞场地和定位点。
            var set = DreamArenaSet.FindIn(SceneManager.GetActiveScene());
            var placed = set != null ? set.ShowOnly(config.mapName) : null;
            var boundary = placed != null ? placed.GetComponentInChildren<MapBoundary>() : null;
            if (placed == null)
            {
                bool missingArt = !string.IsNullOrEmpty(arena.artPrefabPath) && !BuildArt(arena, out boundary);
                if (boundary == null && (arena.buildWhiteBoxField || missingArt) && GameObject.Find("floor") == null)
                {
                    if (config.mapName == "Climbing")
                        boundary = BuildField(arena, null, Resources.Load<Material>("Prefab/Map/Climbing/Highland"),
                            Resources.Load<Material>("Prefab/Map/Climbing/Ridge"));
                    else boundary = BuildField(arena);
                }
            }
            WarnDuplicatedMarkers();
            BuildLight(arena);
            BuildMarkers(arena);
            if (online != null)
            {
                for (int i = 0; i < online.Players.Count; i++)
                    GameObject.Find($"player{i + 1}position").transform.position = online.Spawn(i);
            }
            else if (placed == null && config.mapName == "BlackAndWhite")
            {
                // 仅原 Resources 预制体缺少场景中的出生点覆盖。
                GameObject.Find("player1position").transform.position = TilesStart;
            }
            DreamDreamGame.Active?.Solo?.PrepareSpawns();
            BuildBulletPool();
            BuildHUD(config.mapName);
            BuildCamera(arena, boundary);

            Debug.Log($"[MapSceneBuilder] 场地就绪：{config.displayName}（边长 {arena.fieldSize}）");
        }

        internal static readonly Vector3 TilesStart = new Vector3(-9, 0, -3);

        // ── 美术与环境 ────────────────────────────────────────────────────

        /// <summary>
        /// 实例化本张地图专属的美术预制体。
        /// 预制体里可以直接摆好 floor / wall / player1position / dreamerposition /
        /// CockroachesPosition 等节点，后续步骤发现同名物体就不再生成白盒版本。
        /// </summary>
        private static bool BuildArt(MapArenaConfig arena, out MapBoundary boundary)
        {
            boundary = null;
            GameObject prefab = Resources.Load<GameObject>(arena.artPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[MapSceneBuilder] 找不到地图美术预制体：Resources/{arena.artPrefabPath}，本局退回白盒场地。");
                return false;
            }

            bool swarm = arena.artPrefabPath == "Prefab/Map/CockroachesSea";
            GameObject staging = null;
            if (swarm)
            {
                staging = new GameObject("Map setup");
                staging.SetActive(false);
            }
            GameObject art = Object.Instantiate(
                prefab,
                arena.artPrefabPosition,
                Quaternion.AngleAxis(arena.artPrefabRotationY, Vector3.up),
                swarm ? staging.transform : null);
            if (swarm)
            {
                DisableLegacySwarmNodes(art.transform);
                art.transform.SetParent(null, true);
                Object.Destroy(staging);
            }
            // 克隆名带 (Clone)，去掉以免美术预制体里按名字找节点时对不上。
            art.name = prefab.name;

            float scale = arena.artPrefabScale <= 0f ? 1f : arena.artPrefabScale;
            art.transform.localScale = prefab.transform.localScale * scale;
            boundary = art.GetComponentInChildren<MapBoundary>();

            return true;
        }

        // 烘焙及旧场景的临时实例共用同一套识别条件，不改源 Prefab 或第 10 个子树。
        internal static void DisableLegacySwarmNodes(Transform root, System.Action<GameObject> record = null)
        {
            if (root.childCount > 14 && root.GetChild(10).name == "CockroachesSea")
            {
                var wrapper = root.GetChild(14);
                if (wrapper.name == "CockroachesSea" && wrapper.childCount > 10 &&
                    wrapper.GetChild(10).name == "CockroachesSea") Disable(wrapper.gameObject);
            }
            var previousManager = root.Find("DreamDreamGame");
            if (previousManager != null) Disable(previousManager.gameObject);

            void Disable(GameObject node)
            {
                node.SetActive(false);
                record?.Invoke(node);
            }
        }

        /// <summary>
        /// 检查关键定位点有没有重名。运行时全靠 <c>GameObject.Find</c> 按名字取，
        /// 重名时只会返回其中任意一个，出生点/刷怪点会随机落到另一组上，很难查。
        /// </summary>
        private static void WarnDuplicatedMarkers()
        {
            string[] uniqueNames =
            {
                "floor", "player1position", "dreamerposition", "DreamerShotPosition", "CockroachesPosition",
            };

            Transform[] all = Object.FindObjectsOfType<Transform>();
            foreach (string markerName in uniqueNames)
            {
                int count = 0;
                foreach (Transform t in all)
                {
                    if (t.name == markerName) count++;
                }

                if (count > 1)
                {
                    Debug.LogWarning($"[MapSceneBuilder] 场景里有 {count} 个名为 {markerName} 的物体，" +
                                     $"GameObject.Find 只会取到其中一个，请在美术预制体里删掉多余的。");
                }
            }
        }

        /// <summary>按配置切天空盒与环境光。留空则保持场景默认设置。</summary>
        private static void BuildEnvironment(MapArenaConfig arena)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = arena.ambientColor;

            if (string.IsNullOrEmpty(arena.skyboxMaterialPath)) return;

            Material skybox = Resources.Load<Material>(arena.skyboxMaterialPath);
            if (skybox == null)
            {
                Debug.LogWarning($"[MapSceneBuilder] 找不到天空盒材质：Resources/{arena.skyboxMaterialPath}");
                return;
            }

            RenderSettings.skybox = skybox;
        }

        // ── 场地 ──────────────────────────────────────────────────────────

        /// <summary>旧白盒和编辑器制作的场地使用完全相同的尺寸、碰撞体、标签和层。</summary>
        internal static MapBoundary BuildField(MapArenaConfig arena, Transform parent = null,
            Material groundMaterial = null, Material wallMaterial = null)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(parent, false);
            floor.name = "floor";
            floor.tag = "land";
            floor.layer = LayerMask.NameToLayer("land");
            // Plane 原始边长是 10，所以缩放要除以 10。
            floor.transform.localScale = new Vector3(arena.fieldSize / 10f, 1f, arena.fieldSize / 10f);
            SetSurface(floor, groundMaterial, arena.groundColor);

            float half = arena.fieldSize / 2f;
            float thickness = arena.wallThickness;
            float span = arena.fieldSize + thickness * 2f;
            float y = arena.wallHeight / 2f;

            CreateWall("wall_North", new Vector3(0, y, half), new Vector3(span, arena.wallHeight, thickness));
            var front = CreateWall("wall_South", new Vector3(0, y, -half), new Vector3(span, arena.wallHeight, thickness));
            CreateWall("wall_East", new Vector3(half, y, 0), new Vector3(thickness, arena.wallHeight, span));
            CreateWall("wall_West", new Vector3(-half, y, 0), new Vector3(thickness, arena.wallHeight, span));
            var boundary = floor.AddComponent<MapBoundary>();
            boundary.ground = floor.GetComponent<Collider>();
            floor.AddComponent<ArenaCameraView>().frontWall = front;
            return boundary;

            Renderer CreateWall(string wallName, Vector3 position, Vector3 scale)
            {
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.SetParent(parent, false);
                wall.name = wallName;
                wall.tag = "wall";
                wall.layer = LayerMask.NameToLayer("Wall");
                wall.transform.localPosition = position;
                wall.transform.localScale = scale;
                SetSurface(wall, wallMaterial, arena.wallColor);
                return wall.GetComponent<Renderer>();
            }
        }

        /// <summary>
        /// 生成 IMap / 规则处理器 / Boss AI 会按名字抓取的定位点。
        /// 美术预制体里已经摆好同名节点的，直接复用，不覆盖美术摆的位置。
        /// </summary>
        private static void BuildMarkers(MapArenaConfig arena)
        {
            int playerNum = Mathf.Max(1, arena.playerNum);
            for (int i = 0; i < playerNum; i++)
            {
                // 多人时沿圆周均分，单人时固定在场地南侧。
                float angle = playerNum == 1 ? 180f : 360f / playerNum * i;
                Vector3 offset = Quaternion.AngleAxis(angle, Vector3.up) * new Vector3(0, 0, arena.playerSpawnDistance);
                CreateMarker($"player{i + 1}position", offset);
            }

            CreateMarker("dreamerposition", arena.dreamerSpawnPosition);
            CreateMarker("DreamerShotPosition", arena.dreamerShotPosition);

            if (GameObject.Find("CockroachesPosition") != null) return;

            GameObject root = new GameObject("CockroachesPosition");
            int pointNum = Mathf.Max(1, arena.enemySpawnPointNum);
            for (int i = 0; i < pointNum; i++)
            {
                float angle = 360f / pointNum * i;
                Vector3 offset = Quaternion.AngleAxis(angle, Vector3.up) * new Vector3(0, 0, arena.enemySpawnRadius);
                GameObject point = new GameObject($"spawnPoint{i + 1}");
                point.transform.SetParent(root.transform);
                point.transform.position = offset;
            }
        }

        private static void CreateMarker(string markerName, Vector3 position)
        {
            if (GameObject.Find(markerName) != null) return;

            GameObject marker = new GameObject(markerName);
            marker.transform.position = position;
        }

        private static void SetSurface(GameObject go, Material material, Color color)
        {
            var renderer = go.GetComponent<Renderer>();
            if (material != null) renderer.sharedMaterial = material;
            else renderer.material.color = color;
        }

        /// <summary>生成兜底平行光。美术预制体自带任意平行光时跳过，避免打两遍。</summary>
        private static void BuildLight(MapArenaConfig arena)
        {
            if (!arena.buildLight) return;

            Light[] lights = Object.FindObjectsOfType<Light>();
            foreach (Light existing in lights)
            {
                if (existing.type == LightType.Directional) return;
            }

            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = arena.lightColor;
            light.intensity = arena.lightIntensity;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(arena.lightRotation);
        }

        private static void BuildBulletPool()
        {
            if (BulletPool.poolInstance != null) return;

            GameObject pool = new GameObject("BulletPool");
            pool.AddComponent<BulletPool>();
        }

        // ── HUD ───────────────────────────────────────────────────────────

        private static void BuildHUD(string map)
        {
            BuildEventSystem();
            var prefab = Resources.Load<GameObject>("UI/DreamMenu/BattlePanel");
            if (prefab != null)
            {
                var panel = Object.Instantiate(prefab).GetComponent<IManager.BattlePanel>();
                panel.name = "Canvas";
                panel.Open(map);
                return;
            }

            GameObject canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            CreateBar("CurrentHP", canvasGo.transform, new Vector2(40, -40), new Color(0.9f, 0.22f, 0.26f));
            CreateBar("CurrentSan", canvasGo.transform, new Vector2(40, -84), new Color(0.35f, 0.52f, 0.95f));

            CreateText("mapNameUI", canvasGo.transform, new Vector2(40, -136), 34);
            CreateText("mapIntroduceUI", canvasGo.transform, new Vector2(40, -182), 22);
            CreateText("missionIntroduceUI", canvasGo.transform, new Vector2(40, -222), 22);
            CreateText("taskProgressUI", canvasGo.transform, new Vector2(40, -262), 22);
        }

        /// <summary>
        /// UI 按钮要能点，场景里必须有 EventSystem。
        /// 输入模块沿用其它页面场景的 StandaloneInputModule，保持一致。
        /// </summary>
        private static void BuildEventSystem()
        {
            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null) return;

            GameObject eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        /// <summary>建一条只读进度条。PlayerInfoUI 只会写 Slider.value，所以不需要 handle。</summary>
        /// <param name="barName">物体名，必须与 PlayerInfoUI 里 Find 的名字一致</param>
        /// <param name="parent">父节点（Canvas）</param>
        /// <param name="anchoredPosition">左上角锚定坐标</param>
        /// <param name="fillColor">填充色</param>
        private static void CreateBar(string barName, Transform parent, Vector2 anchoredPosition, Color fillColor)
        {
            GameObject barGo = new GameObject(barName, typeof(RectTransform), typeof(Slider));
            RectTransform rect = SetupRect(barGo, parent, anchoredPosition, new Vector2(360, 28));

            GameObject backgroundGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            RectTransform backgroundRect = SetupRect(backgroundGo, rect, Vector2.zero, Vector2.zero);
            Stretch(backgroundRect);
            backgroundGo.GetComponent<Image>().color = new Color(0, 0, 0, 0.5f);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            RectTransform fillRect = SetupRect(fillGo, rect, Vector2.zero, Vector2.zero);
            Stretch(fillRect);
            fillGo.GetComponent<Image>().color = fillColor;

            Slider slider = barGo.GetComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.interactable = false;
            slider.fillRect = fillRect;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.value = 1;
        }

        private static Text CreateText(string textName, Transform parent, Vector2 anchoredPosition, int fontSize)
        {
            GameObject textGo = new GameObject(textName, typeof(RectTransform), typeof(Text));
            SetupRect(textGo, parent, anchoredPosition, new Vector2(760, 40));

            Text text = textGo.GetComponent<Text>();
            text.font = _uiFont;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>把 RectTransform 锚到父节点左上角。size 传 Vector2.zero 表示不改尺寸。</summary>
        private static RectTransform SetupRect(GameObject go, Transform parent, Vector2 anchoredPosition, Vector2 size)
        {
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = anchoredPosition;
            if (size != Vector2.zero)
            {
                rect.sizeDelta = size;
            }

            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // ── 摄像机 ────────────────────────────────────────────────────────

        /// <summary>
        /// 生成跟随摄像机。美术预制体自带摄像机时复用它，只补挂跟随脚本，
        /// 否则会出现两台相机 + 两个 AudioListener。
        /// </summary>
        private static void BuildCamera(MapArenaConfig arena, MapBoundary boundary)
        {
            Camera existing = Object.FindObjectOfType<Camera>();
            GameObject cameraGo;
            if (existing != null)
            {
                cameraGo = existing.gameObject;
            }
            else
            {
                cameraGo = new GameObject("Main Camera");
                cameraGo.tag = "MainCamera";
                cameraGo.AddComponent<Camera>();
                cameraGo.AddComponent<AudioListener>();
            }

            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = arena.cameraOffset;
            cameraGo.transform.rotation = Quaternion.Euler(arena.cameraPitch, 0, 0);

            ArenaCameraFollow follow = cameraGo.GetComponent<ArenaCameraFollow>();
            if (follow == null) follow = cameraGo.AddComponent<ArenaCameraFollow>();
            follow.Configure(arena.cameraOffset, boundary, arena.fieldSize,
                arena.cameraMode == MapArenaConfig.CameraMode.ThirdPerson
                    ? arena.thirdPerson ?? new MapArenaConfig.OrbitSettings() : null,
                arena.dreamerSpawnPosition);
        }
    }
}
