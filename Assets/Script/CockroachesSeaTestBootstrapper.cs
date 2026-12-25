using System.Collections;
using Script.Charactor;
using Script.Map;
using UnityEngine;

/// <summary>
/// 蟑螂海快速测试启动器（零配置，零 prefab，零 ScriptableObject）。
///
/// 用法：
///   1. 打开任意含 Camera 的场景（或新建空场景）
///   2. 新建空 GameObject，命名随意，挂上此脚本
///   3. 按 Play 即可：WASD 移动，鼠标瞄准，左键/Hold 射击
///
/// 此脚本完全绕过 UI 选角/选武器/选地图流程，所有对象均用代码构建。
/// </summary>
public class CockroachesSeaTestBootstrapper : MonoBehaviour
{
    [Header("角色参数")]
    [Range(1f, 15f)]  public float characterSpeed = 5f;
    [Range(1, 30)]    public int   characterHP     = 10;

    [Header("武器参数")]
    [Range(0.05f, 1f)] public float fireRate    = 0.2f;
    [Range(5f,   50f)] public float bulletSpeed = 25f;
    [Range(1, 5)]      public int   bulletDamage = 1;

    [Header("蟑螂海参数")]
    [Range(0.5f, 5f)]  public float cockroachSpawnRate = 2f;
    [Range(5, 30)]     public int   cockroachMaxNum    = 15;
    [Range(3f, 30f)]   public float winSustainSeconds  = 10f;

    // ── 运行时 ────────────────────────────────────────────────────────────
    private GameObject           _playerGo;
    private SimpleInlineCharacter _character;
    private SimpleInlineWeapon    _weapon;
    private CockroachesSeaRuleHandler _handler;
    private IMap                  _map;

    private bool _gameRunning = false;

    // ── Start ─────────────────────────────────────────────────────────────
    private IEnumerator Start()
    {
        yield return null; // 等场景 Awake 完成

        EnsureBulletPool();
        EnsureCamera();
        EnsureSceneMarkers();
        BuildPlayer();

        // 手动初始化各子系统（绕过 DreamDreamGame.Initinal 对 ScriptableObject 的依赖）
        BootSystems();
        _gameRunning = true;

        Debug.Log("[CockroachesSeaTestBootstrapper] ✅ 蟑螂海测试启动！\n" +
                  "WASD = 移动  |  鼠标 = 瞄准  |  左键 = 射击\n" +
                  $"消灭蟑螂，保持 {winSustainSeconds}s 清屏 = 天使胜；蟑螂达到 {cockroachMaxNum} 只 = 恶魔胜");
    }

    // ── Update ────────────────────────────────────────────────────────────
    private void Update()
    {
        if (!_gameRunning) return;

        // 处理输入
        HandleInput();

        // 地图逻辑帧（蟑螂生成 + 任务检查）
        _map?.MapUpdata();

        // GameOver 判断（绕过 DreamDreamGame，直接问 Handler）
        int result = _handler?.CheckMission() ?? 0;
        if (result != 0)
        {
            _gameRunning = false;
            OnGameOverTest(result);
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    // 构建玩家
    // ─────────────────────────────────────────────────────────────────────
    private void BuildPlayer()
    {
        _playerGo = new GameObject("TestPlayer");
        _playerGo.transform.position = new Vector3(0, 0.5f, 0);

        // 视觉体
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "PlayerBody";
        body.transform.SetParent(_playerGo.transform, false);
        body.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
        body.GetComponent<Renderer>().material.color = new Color(0.2f, 0.8f, 1f);
        Destroy(body.GetComponent<CapsuleCollider>());

        // 朝向指示器
        var dir = GameObject.CreatePrimitive(PrimitiveType.Cube);
        dir.name = "FacingIndicator";
        dir.transform.SetParent(body.transform, false);
        dir.transform.localPosition = new Vector3(0, 0, 0.6f);
        dir.transform.localScale    = new Vector3(0.2f, 0.2f, 0.4f);
        dir.GetComponent<Renderer>().material.color = Color.red;
        Destroy(dir.GetComponent<BoxCollider>());

        // 碰撞体（根节点）
        var col    = _playerGo.AddComponent<CapsuleCollider>();
        col.height = 1.4f;
        col.radius = 0.35f;

        // Rigidbody（锁旋转 + 锁 Y 轴）
        var rb          = _playerGo.AddComponent<Rigidbody>();
        rb.useGravity   = false;
        rb.constraints  = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;

        // 枪口
        var muzzleGo = new GameObject("Muzzle");
        muzzleGo.transform.SetParent(_playerGo.transform, false);
        muzzleGo.transform.localPosition = new Vector3(0, 0, 0.6f);

        // 武器
        var weaponGo = new GameObject("Weapon");
        weaponGo.transform.SetParent(_playerGo.transform, false);
        _weapon            = weaponGo.AddComponent<SimpleInlineWeapon>();
        _weapon.fireRate    = fireRate;
        _weapon.bulletSpeed = bulletSpeed;
        _weapon.damage      = bulletDamage;
        _weapon.muzzleRef   = muzzleGo.transform;

        // 角色组件
        _character          = _playerGo.AddComponent<SimpleInlineCharacter>();
        _character.hp       = characterHP;
        _character.speed    = characterSpeed;
        _character.weaponRef = _weapon;
    }

    // ─────────────────────────────────────────────────────────────────────
    // 初始化战斗子系统
    // ─────────────────────────────────────────────────────────────────────
    private void BootSystems()
    {
        // 手动设置 belong & 注册阵营（绕过 CharacterSystem）
        _character.SetBelong(1); // 天使阵营 = 1
        _weapon.ownerBelong = 1;

        // 地图
        _handler = new CockroachesSeaRuleHandler
        {
            createRate     = cockroachSpawnRate,
            maxNum         = cockroachMaxNum,
            winSustainTime = winSustainSeconds,
        };
        var config = new MapConfig
        {
            id          = 999,
            mapName     = "CockroachesSea_Test",
            displayName = "蟑螂海（测试）",
            description = $"消灭蟑螂，保持{winSustainSeconds}s清屏获胜；蟑螂超过{cockroachMaxNum}只失败。",
        };
        _map = new IMap(config, _handler);

        // 初始化地图（找出生点）
        _map.MapBegin();

        // 把玩家放到出生点
        var positions = _map.GetInitCharacterPosition();
        if (positions.Length > 0)
            _playerGo.transform.position = positions[0] + new Vector3(0, 0.5f, 0);
    }

    // ─────────────────────────────────────────────────────────────────────
    // 简单键鼠输入（不依赖 InputSystem）
    // ─────────────────────────────────────────────────────────────────────
    private void HandleInput()
    {
        if (_character == null) return;

        // 移动
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");
        var   moveDir = new Vector3(h, 0, v).normalized;
        _playerGo.transform.position += moveDir * characterSpeed * Time.deltaTime;

        // 鼠标瞄准 → 旋转角色
        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, 200f, LayerMask.GetMask("land", "Default")))
        {
            Vector3 lookDir = hit.point - _playerGo.transform.position;
            lookDir.y = 0;
            if (lookDir != Vector3.zero)
                _playerGo.transform.rotation = Quaternion.LookRotation(lookDir);

            // 把 muzzle target 设置给武器
            _weapon.aimTarget = hit.point;
        }

        // 射击（按住左键持续射击）
        if (Input.GetMouseButton(0))
        {
            _weapon.TryFire();
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    // 场景辅助
    // ─────────────────────────────────────────────────────────────────────
    private static void EnsureBulletPool()
    {
        if (BulletPool.poolInstance != null) return;
        var go = new GameObject("BulletPool");
        DontDestroyOnLoad(go);
        go.AddComponent<BulletPool>();
    }

    private static void EnsureCamera()
    {
        if (Camera.main != null) return;
        var cam = new GameObject("MainCamera");
        cam.tag = "MainCamera";
        cam.AddComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
        cam.AddComponent<AudioListener>();
        cam.transform.position    = new Vector3(0, 18, -4);
        cam.transform.eulerAngles = new Vector3(65, 0, 0);
    }

    private void EnsureSceneMarkers()
    {
        // 地面（land 层，供射线检测）
        if (GameObject.Find("Ground") == null)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(5, 1, 5);
            ground.GetComponent<Renderer>().material.color = new Color(0.3f, 0.3f, 0.3f);
            ground.layer = LayerMask.NameToLayer("Default");
        }

        // 玩家出生点
        EnsureMarker("player1position", Vector3.zero);

        // Dreamer 位置
        EnsureMarker("dreamerposition", new Vector3(0, 0, 14));

        // 蟑螂出生点
        if (GameObject.Find("CockroachesPosition") == null)
        {
            var root = new GameObject("CockroachesPosition");
            Vector3[] pts =
            {
                new Vector3( 7, 0,  7), new Vector3(-7, 0,  7),
                new Vector3( 7, 0, -4), new Vector3(-7, 0, -4),
                new Vector3(10, 0,  2), new Vector3(-10,0,  2),
                new Vector3( 0, 0, 10),
            };
            foreach (Vector3 p in pts)
            {
                var pt = new GameObject("spawnPt");
                pt.transform.SetParent(root.transform);
                pt.transform.position = p;
            }
        }
    }

    private static void EnsureMarker(string name, Vector3 pos)
    {
        if (GameObject.Find(name) != null) return;
        var go = new GameObject(name);
        go.transform.position = pos;
    }

    // ── GameOver 回调（测试版，只打 Log）─────────────────────────────────
    public void OnGameOverTest(int race)
    {
        _gameRunning = false;
        string msg = race switch
        {
            1 => "🕊 天使胜利！蟑螂已被消灭。",
            2 => "😈 恶魔胜利！蟑螂太多了。",
            _ => "游戏结束。",
        };
        Debug.Log($"[CockroachesSeaTestBootstrapper] {msg}");
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// 内联轻量角色（无 Animator 依赖，专为测试）
// ═════════════════════════════════════════════════════════════════════════════
public class SimpleInlineCharacter : ICharacter
{
    [HideInInspector] public int   hp       = 10;
    [HideInInspector] public float speed    = 5f;
    [HideInInspector] public SimpleInlineWeapon weaponRef;

    protected override void Awake()
    {
        // 跳过 base.Awake()，避免找 Animator（测试用，无动画）
        m_HP     = hp;
        m_Speed  = speed;
        m_Race   = 1;
        m_Belong = 1;
    }

    public override void Attack()            { weaponRef?.TryFire(); }
    public override void Skill()             { }
    public override void EffectiveAttack(ICharacter t) { }
    public override void UnderAttack()       { }
    public override void DamageModifiers()   { }

    protected override void Destroy() { UnityEngine.Object.Destroy(gameObject); }
    protected override void Die()     { }
}

// ═════════════════════════════════════════════════════════════════════════════
// 内联轻量武器
// ═════════════════════════════════════════════════════════════════════════════
public class SimpleInlineWeapon : IWeapon
{
    [HideInInspector] public float  fireRate    = 0.2f;
    [HideInInspector] public float  bulletSpeed = 25f;
    [HideInInspector] public int    damage      = 1;
    [HideInInspector] public Transform muzzleRef;
    [HideInInspector] public Vector3   aimTarget;
    [HideInInspector] public int       ownerBelong = 1;

    private float _timer = 0f;

    private new void Update() => _timer += Time.deltaTime;

    public override void Fire() => TryFire();

    public void TryFire()
    {
        if (_timer < fireRate) return;
        _timer = 0f;
        SpawnBullet();
    }

    private void SpawnBullet()
    {
        Transform origin = muzzleRef != null ? muzzleRef : transform;
        Vector3 dir = aimTarget != Vector3.zero
            ? (aimTarget - origin.position).normalized
            : transform.forward;
        dir.y = 0;
        if (dir == Vector3.zero) dir = Vector3.forward;

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "InlineBullet";
        go.transform.position   = origin.position;
        go.transform.localScale = Vector3.one * 0.25f;
        go.GetComponent<Renderer>().material.color = Color.yellow;

        // Trigger
        go.GetComponent<SphereCollider>().isTrigger = true;

        var rb          = go.AddComponent<Rigidbody>();
        rb.useGravity   = false;
        rb.constraints  = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        rb.velocity     = dir * bulletSpeed;

        var b        = go.AddComponent<SimpleInlineBullet>();
        b.damage     = damage;
        b.speed      = bulletSpeed;
        b.SetBelong(ownerBelong);

        UnityEngine.Object.Destroy(go, 4f);
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// 内联轻量子弹
// ═════════════════════════════════════════════════════════════════════════════
public class SimpleInlineBullet : IBullet
{
    [HideInInspector] public int   damage = 1;
    [HideInInspector] public float speed  = 25f;

    private bool _used = false;

    protected void Awake()
    {
        m_Atk          = damage;
        m_Speed        = speed;
        m_CollisionNum = 0;
        m_HP           = 1;
    }

    protected override void OnEnable() { } // 不走 IBullet 的表现体逻辑

    private void OnTriggerEnter(Collider other)
    {
        if (_used) return;

        // 跳过同阵营 & 自身
        if (other.GetComponent<SimpleInlineBullet>() != null) return;
        if (other.GetComponent<SimpleInlineCharacter>() != null) return; // 不打自己

        if (other.TryGetComponent<Cockroach>(out Cockroach cockroach))
        {
            // Cockroach.OnTriggerEnter 会处理计数，这里仅触发碰撞即可
            // （Cockroach 自己会监听 IBullet tag）
            // 但 Cockroach 目前监听的是 IBullet 接口，直接由它处理，此处销毁子弹
            _used = true;
            UnityEngine.Object.Destroy(gameObject);
            return;
        }

        // 打到其他 HPElement
        if (other.TryGetComponent<HPElement>(out HPElement hp))
        {
            int myBelong     = GetBelong();
            int victimBelong = hp.GetBelong();
            if (myBelong != victimBelong)
            {
                hp.SetHP(-damage);
                _used = true;
                UnityEngine.Object.Destroy(gameObject);
            }
        }
    }

    public override string GetBulletName() => "InlineBullet";
    public override void   Move()          { }
    protected override void Die()          { }
}

// ═════════════════════════════════════════════════════════════════════════════
// 内联简单蟑螂（若没有 prefab，由代码生成）
// ═════════════════════════════════════════════════════════════════════════════
/// <summary>
/// 若 Resources/Prefab/Map/Cockroach 不存在，CockroachesSeaRuleHandler 会调用此工具生成。
/// </summary>
public static class CockroachFactory
{
    public static void Spawn(Vector3 pos)
    {
        GameObject go = Resources.Load<GameObject>("Prefab/Map/Cockroach");
        if (go != null)
        {
            UnityEngine.Object.Instantiate(go, pos, Quaternion.Euler(0, UnityEngine.Random.Range(0f,360f), 0));
            return;
        }

        // Fallback：纯代码构建蟑螂
        var cockroachGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cockroachGo.name = "Cockroach_Inline";
        cockroachGo.transform.position   = pos;
        cockroachGo.transform.localScale  = new Vector3(0.4f, 0.1f, 0.6f);
        cockroachGo.GetComponent<Renderer>().material.color = new Color(0.3f, 0.15f, 0f);

        // 碰撞（Trigger，让子弹能碰到）
        var col        = cockroachGo.GetComponent<Collider>();
        col.isTrigger  = true;

        // Rigidbody
        var rb          = cockroachGo.AddComponent<Rigidbody>();
        rb.useGravity   = false;
        rb.constraints  = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;

        // 蟑螂组件 + 移动
        var c         = cockroachGo.AddComponent<Cockroach>();
        c.moveSpeed   = UnityEngine.Random.Range(1.5f, 3.5f);

        cockroachGo.AddComponent<SimpleCockroachMover>();

        CockroachesSeaRuleHandler.ChangeCount(1);
    }
}

/// <summary>简单随机游走（替代行为树，用于测试）。</summary>
public class SimpleCockroachMover : MonoBehaviour
{
    private Vector3 _dir;
    private float   _changeTimer;
    private float   _changeInterval = 2f;
    private float   _speed;

    private void Awake()
    {
        _speed = GetComponent<Cockroach>()?.moveSpeed ?? 2f;
        PickNewDir();
    }

    private void Update()
    {
        transform.position += _dir * _speed * Time.deltaTime;

        _changeTimer += Time.deltaTime;
        if (_changeTimer >= _changeInterval)
        {
            PickNewDir();
            _changeTimer = 0f;
        }

        // 简单边界反弹（场地 ±12）
        Vector3 p = transform.position;
        if (Mathf.Abs(p.x) > 12 || Mathf.Abs(p.z) > 12)
        {
            _dir = -_dir;
            PickNewDir();
        }
    }

    private void PickNewDir()
    {
        float angle = UnityEngine.Random.Range(0f, 360f) * Mathf.Deg2Rad;
        _dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)).normalized;
        transform.forward = _dir;
        _changeInterval = UnityEngine.Random.Range(1f, 3f);
    }
}
