using Script.Charactor.Pattern;
using UnityEngine;

namespace Script.Charactor.Bullet
{
    public interface IBulletMotionState
    {
        void Reset();
    }

    /// <summary>
    /// 数据驱动的通用子弹。取代旧的「每种子弹一个 IBullet 子类」的做法：
    /// 一颗子弹的数值（伤害/速度/碰撞次数）、表现（模型/拖尾/爆炸）、运动行为
    /// 全部来自 <see cref="BulletConfig"/>，运动交给 <see cref="IBulletMoveStrategy"/> 策略。
    ///
    /// 只需一个「基础预制体」（Rigidbody + Collider(Trigger) + Renderer(阵营材质) + 本组件），
    /// 配上不同的 BulletConfig 资产，就能表达出各种子弹，无需再新建子类和预制体。
    ///
    /// 生命周期配合对象池（BulletPool）：
    ///   - 工厂 <see cref="BulletFactory"/> 先在「模板」上 <see cref="Configure"/>；
    ///   - 池从模板 Instantiate 出实例（配置引用随之拷贝）；
    ///   - 每次激活（OnEnable）按配置补齐表现并触发策略 OnSpawn。
    /// </summary>
    public class DataBullet : IBullet
    {
        [SerializeField] private BulletConfig _config;

        private IBulletMoveStrategy _moveStrategy;
        private bool _configApplied;
        public IBulletMotionState MotionState { get; set; }
        private EmitLayer _patternLayer;
        private int _lastGroundCell = -1;

        /// <summary>追踪类策略使用的目标缓存（per-子弹状态）。</summary>
        public GameObject TrackTarget { get; set; }

        private void Awake()
        {
            if (m_Rigidbody == null)
            {
                m_Rigidbody = GetComponent<Rigidbody>();
            }
        }

        /// <summary>
        /// 应用配置：写入数值、选定运动策略、加载表现资源。
        /// 由工厂在模板上调用；实例复用时也会在 OnEnable 里确保已应用。
        /// </summary>
        public void Configure(BulletConfig config)
        {
            _config = config;
            _configApplied = false;
            ApplyConfig();
        }

        private void ApplyConfig()
        {
            if (_config == null || _configApplied)
            {
                return;
            }

            m_Atk = _config.damage;
            m_Speed = _config.speed;
            m_CollisionNum = _config.collisionNum;
            _moveStrategy = BulletMoveStrategyFactory.Get(_config.moveType);

            LoadModelIfNeeded();
            _configApplied = true;
        }

        private void LoadModelIfNeeded()
        {
            if (m_BulletGameObject != null || _config == null || string.IsNullOrEmpty(_config.modelPrefabPath))
            {
                return;
            }

            BulletGameObject modelPrefab = Resources.Load<BulletGameObject>(_config.modelPrefabPath);
            if (modelPrefab != null)
            {
                m_BulletGameObject = modelPrefab;
            }
            else
            {
                Debug.LogError($"[DataBullet] 找不到子弹模型资源：Resources/{_config.modelPrefabPath}（bulletName={_config.bulletName}）");
            }
        }

        protected override void OnEnable()
        {
            ApplyConfig();
            base.OnEnable();

            // 用配置覆盖表现体实例的拖尾/爆炸特效（作用于实例，不改原资产）。
            ApplyEffectOverrides();

            _moveStrategy?.OnSpawn(this);
        }

        private void ApplyEffectOverrides()
        {
            if (_config == null || tempGameObject == null)
            {
                return;
            }

            bool hasTrail = !string.IsNullOrEmpty(_config.trailPrefabPath);
            bool hasExplosion = !string.IsNullOrEmpty(_config.explosionPrefabPath);
            if (!hasTrail && !hasExplosion)
            {
                return;
            }

            if (tempGameObject.TryGetComponent(out BulletGameObject bulletGameObject))
            {
                GameObject trail = hasTrail ? Resources.Load<GameObject>(_config.trailPrefabPath) : null;
                GameObject explosion = hasExplosion ? Resources.Load<GameObject>(_config.explosionPrefabPath) : null;
                bulletGameObject.Setup(trail, explosion);
            }
        }

        protected override void OnDisable()
        {
            MotionState?.Reset();
            _patternLayer = null;
            _lastGroundCell = -1;
            base.OnDisable();
        }

        private void Update() => Move();

        internal bool PatternDriven => _moveStrategy is IPatternShotStrategy;

        internal void BindPattern(EmitLayer layer) => _patternLayer = layer;

        internal void AdvancePattern(float delta) => _moveStrategy?.Move(this, delta);

        public void ReportGroundSegment(Vector3 from, Vector3 to)
        {
            if (_config == null || !_config.isPhysical || _patternLayer?.interactWithGround == false || !isActiveAndEnabled) return;
            var game = DreamDreamGame.Active;
            if (game != null && game.Initialized && !game.IsReplica && game.Rules is IPhysicalProjectileField field)
                field.GroundSegment(from, to, ref _lastGroundCell);
        }

        public BulletConfig GetConfig()
        {
            return _config;
        }

        public Rigidbody GetRigidbody()
        {
            return m_Rigidbody;
        }

        public override string GetBulletName()
        {
            return _config != null ? _config.bulletName : name;
        }

        public override void Move()
        {
            if (!PatternDriven) _moveStrategy?.Move(this, Time.deltaTime);
        }

        protected override void Die()
        {
        }
    }
}
