using System.Collections.Generic;
using Script.Charactor;
using Script.PageState;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 极简白盒关卡启动器。
///
/// 与 <see cref="CockroachesSeaTestBootstrapper"/> 的区别：本类**不绕过**任何东西，
/// 完整走 DreamDreamGame + 四张配置表 + DataWeapon/DataBullet + PlayerInputHandler 的真实管线，
/// 只是把布景换成代码生成的白盒（地板 + 四面围墙 + 出生点 + HUD + 摄像机）。
/// 用途是隔离问题：白盒跑得通说明管线没毛病，锅在 BattleState 场景资产上。
///
/// 用法：打开 Assets/Scenes/WhiteBoxTest.unity 直接 Play。
/// </summary>
public class WhiteBoxTestBootstrapper : MonoBehaviour
{
    [Header("战斗配置（填四张配置表里的名字）")]
    [SerializeField] private string _mapName = "CockroachesSea";//地图名，见 MapConfigTable
    [SerializeField] private string _characterName = "Light";//角色名，见 CharacterConfigTable
    [SerializeField] private string _weaponName = "ShotGun3";//武器名，见 WeaponConfigTable
    [SerializeField] private string _bulletName = "NormalBullet";//子弹名，见 BulletConfigTable

    [Header("白盒场地")]
    [SerializeField, Range(20f, 80f)] private float _fieldSize = 40f;//地面边长
    [SerializeField, Range(2f, 15f)] private float _wallHeight = 6f;//围墙高度
    [SerializeField, Range(2, 12)] private int _cockroachSpawnPointNum = 6;//蟑螂出生点数量

    [Header("摄像机")]
    [SerializeField] private Vector3 _cameraOffset = new Vector3(0, 22, -14);//相对玩家的跟随偏移
    [SerializeField, Range(20f, 80f)] private float _cameraPitch = 58f;//俯视角度

    private WhiteBoxBattleState _battleState;
    private Font _uiFont;
    private Text _gameOverText;
    private Transform _cameraTransform;
    private Transform _followTarget;

    private void Awake()
    {
        BuildLight();
        BuildField();
        BuildMarkers();
        BuildBulletPool();
        BuildHUD();
        BuildCamera();
    }

    private void Start()
    {
        Dictionary<string, string> gameInfo = new Dictionary<string, string>
        {
            { "mapname", _mapName },
            { "charactername", _characterName },
            { "weaponname", _weaponName },
            { "bulletname", _bulletName }
        };

        _battleState = new WhiteBoxBattleState(gameInfo, ShowGameOver);
        _battleState.StateBegin();
        BindCameraToPlayer();

        Debug.Log($"[WhiteBoxTest] 白盒关卡已启动：地图={_mapName} 角色={_characterName} 武器={_weaponName} 子弹={_bulletName}");
    }

    private void Update()
    {
        if (_battleState == null) return;

        _battleState.StateUpdate();
    }

    // ── 场地 ──────────────────────────────────────────────────────────────

    /// <summary>
    /// 生成地板与四面围墙。
    /// 地板必须是 land 层：PlayerInputHandler 的鼠标瞄准射线只打 land。
    /// 围墙必须是 Wall 层：IBullet.reflect 的反弹射线用的是 1 &lt;&lt; 7。
    /// </summary>
    private void BuildField()
    {
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "floor";
        floor.tag = "land";
        floor.layer = LayerMask.NameToLayer("land");
        floor.transform.localScale = new Vector3(_fieldSize / 10f, 1, _fieldSize / 10f);
        SetColor(floor, new Color(0.26f, 0.26f, 0.30f));

        float half = _fieldSize / 2f;
        float thickness = 1f;
        float span = _fieldSize + thickness * 2;
        CreateWall("wall_North", new Vector3(0, _wallHeight / 2f, half), new Vector3(span, _wallHeight, thickness));
        CreateWall("wall_South", new Vector3(0, _wallHeight / 2f, -half), new Vector3(span, _wallHeight, thickness));
        CreateWall("wall_East", new Vector3(half, _wallHeight / 2f, 0), new Vector3(thickness, _wallHeight, span));
        CreateWall("wall_West", new Vector3(-half, _wallHeight / 2f, 0), new Vector3(thickness, _wallHeight, span));
    }

    /// <summary>生成一面白盒围墙（tag wall + layer Wall + BoxCollider）。</summary>
    /// <param name="wallName">物体名</param>
    /// <param name="position">世界坐标</param>
    /// <param name="scale">缩放</param>
    private void CreateWall(string wallName, Vector3 position, Vector3 scale)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = wallName;
        wall.tag = "wall";
        wall.layer = LayerMask.NameToLayer("Wall");
        wall.transform.position = position;
        wall.transform.localScale = scale;
        SetColor(wall, new Color(0.55f, 0.55f, 0.62f));
    }

    /// <summary>生成 IMap / CockroachesSeaRuleHandler 会用 GameObject.Find 抓取的定位点。</summary>
    private void BuildMarkers()
    {
        float half = _fieldSize / 2f;
        CreateMarker("player1position", new Vector3(0, 0, -half * 0.5f));
        CreateMarker("dreamerposition", new Vector3(0, 2.9f, half * 0.5f));
        CreateMarker("DreamerShotPosition", new Vector3(0, 2.9f, half * 0.5f));

        GameObject root = new GameObject("CockroachesPosition");
        for (int i = 0; i < _cockroachSpawnPointNum; i++)
        {
            float angle = 360f / _cockroachSpawnPointNum * i;
            Vector3 offset = Quaternion.AngleAxis(angle, Vector3.up) * new Vector3(0, 0, half * 0.7f);
            GameObject point = new GameObject($"spawnPoint{i + 1}");
            point.transform.SetParent(root.transform);
            point.transform.position = offset;
        }
    }

    private static void CreateMarker(string markerName, Vector3 position)
    {
        GameObject marker = new GameObject(markerName);
        marker.transform.position = position;
    }

    private static void SetColor(GameObject go, Color color)
    {
        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material.color = color;
        }
    }

    private void BuildLight()
    {
        GameObject lightGo = new GameObject("Directional Light");
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(50, -30, 0);
    }

    private static void BuildBulletPool()
    {
        if (BulletPool.poolInstance != null) return;

        GameObject pool = new GameObject("BulletPool");
        pool.AddComponent<BulletPool>();
    }

    // ── HUD ───────────────────────────────────────────────────────────────

    /// <summary>生成 PlayerInfoUI 会用 GameObject.Find 抓取的那 6 个 HUD 节点。</summary>
    private void BuildHUD()
    {
        GameObject canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        CreateBar("CurrentHP", canvasGo.transform, new Vector2(40, -40), new Color(0.90f, 0.22f, 0.26f));
        CreateBar("CurrentSan", canvasGo.transform, new Vector2(40, -84), new Color(0.35f, 0.52f, 0.95f));

        CreateText("mapNameUI", canvasGo.transform, new Vector2(40, -136), 34);
        CreateText("mapIntroduceUI", canvasGo.transform, new Vector2(40, -182), 22);
        CreateText("missionIntroduceUI", canvasGo.transform, new Vector2(40, -222), 22);
        CreateText("taskProgressUI", canvasGo.transform, new Vector2(40, -262), 22);

        _gameOverText = CreateText("GameOverText", canvasGo.transform, new Vector2(0, 0), 72);
        RectTransform gameOverRect = _gameOverText.rectTransform;
        gameOverRect.anchorMin = new Vector2(0.5f, 0.5f);
        gameOverRect.anchorMax = new Vector2(0.5f, 0.5f);
        gameOverRect.pivot = new Vector2(0.5f, 0.5f);
        gameOverRect.anchoredPosition = Vector2.zero;
        _gameOverText.alignment = TextAnchor.MiddleCenter;
        _gameOverText.gameObject.SetActive(false);
    }

    /// <summary>战斗结束时在屏幕中央显示结果。白盒场景不切场景，靠这行字确认流程走通了。</summary>
    /// <param name="winnerRace">胜方阵营：0 = 玩家失败，1 = 梦天使，2 = 梦恶魔</param>
    private void ShowGameOver(int winnerRace)
    {
        string message;
        switch (winnerRace)
        {
            case 1: message = "梦天使胜利！"; break;
            case 2: message = "梦恶魔胜利！"; break;
            default: message = "GAME OVER"; break;
        }

        Debug.Log($"[WhiteBoxTest] 战斗结束：{message}（白盒不切场景，重开请重新 Play）");
        if (_gameOverText == null) return;

        _gameOverText.text = message;
        _gameOverText.gameObject.SetActive(true);
    }

    /// <summary>建一条只读进度条。PlayerInfoUI 只会写 Slider.value，所以不需要 handle。</summary>
    /// <param name="barName">物体名，必须与 PlayerInfoUI 里 Find 的名字一致</param>
    /// <param name="parent">父节点（Canvas）</param>
    /// <param name="anchoredPosition">左上角锚定坐标</param>
    /// <param name="fillColor">填充色</param>
    private void CreateBar(string barName, Transform parent, Vector2 anchoredPosition, Color fillColor)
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

    private Text CreateText(string textName, Transform parent, Vector2 anchoredPosition, int fontSize)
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

    // ── 摄像机 ────────────────────────────────────────────────────────────

    private void BuildCamera()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            camera = cameraGo.AddComponent<Camera>();
            cameraGo.AddComponent<AudioListener>();
        }

        _cameraTransform = camera.transform;
        _cameraTransform.position = _cameraOffset;
        _cameraTransform.rotation = Quaternion.Euler(_cameraPitch, 0, 0);
    }

    /// <summary>
    /// 角色生成之后再记录跟随目标。
    /// 这里不用 <see cref="CameraController"/>：它在 mapBounds 未配置时，
    /// ClampToBounds 会把相机钳死在 (0, y, 0)（Bounds 是结构体，那句 == null 恒为 false）。
    /// </summary>
    private void BindCameraToPlayer()
    {
        List<ICharacter> characters = DreamDreamGame.Instance.GetCharacters();
        if (characters == null || characters.Count == 0 || characters[0] == null) return;

        _followTarget = characters[0].transform;
    }

    private void LateUpdate()
    {
        if (_cameraTransform == null || _followTarget == null) return;

        Vector3 desiredPosition = _followTarget.position + _cameraOffset;
        _cameraTransform.position = Vector3.Lerp(_cameraTransform.position, desiredPosition, 0.15f);
    }
}

/// <summary>
/// 白盒测试用的战斗状态。没有 SceneStateController，
/// 战斗结束时把结果回调给启动器显示，而不是去加载 GameOverState 场景。
/// </summary>
public class WhiteBoxBattleState : BattleState
{
    private readonly System.Action<int> _onGameOver;

    public WhiteBoxBattleState(Dictionary<string, string> gameInfo, System.Action<int> onGameOver)
        : base(null, gameInfo)
    {
        _onGameOver = onGameOver;
    }

    /// <summary>白盒的布景由 WhiteBoxTestBootstrapper 自己搭，不能让 MapSceneBuilder 清场重建。</summary>
    protected override void BuildArena()
    {
    }

    public override void ChangeToGameOverState(int winnerRace)
    {
        _onGameOver?.Invoke(winnerRace);
    }
}
