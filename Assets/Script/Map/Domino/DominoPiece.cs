using System.Collections;
using System.Collections.Generic;
using Script.Charactor;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>骨牌的三种状态。</summary>
    public enum DominoState
    {
        /// <summary>直立，参与链条计算，可被打。</summary>
        Standing = 0,

        /// <summary>正在倒下（动态刚体阶段），已退出链条图。</summary>
        Falling = 1,

        /// <summary>已倒地静止，只作为掩体存在。</summary>
        Fallen = 2,
    }

    /// <summary>
    /// 一张多米诺骨牌（策划案 §4）。继承 <see cref="HPElement"/>，
    /// 但**不走普通扣血**：重写 <see cref="TakeDamage"/> 走双向平衡值 B 的逻辑。
    ///
    /// 核心机制回顾：
    ///   * B ∈ [-Hmax, +Hmax]，初始 0。正面挨打 B 增，反面挨打 B 减。
    ///   * 每帧 B 以 R = k_r * weight * playerScale 向 0 回复，不越过 0。
    ///   * |B| 触顶就倒，倒向 B 的反号方向（即倒向输出较低的一侧）。
    ///   * 单次命中 ΔB = -damage * dot(子弹飞行方向, 牌面法线)，
    ///     正对牌面 100%、45° 约 71%、擦侧边 0（等价于策划案的 max(0, cosθ) 双面写法）。
    ///
    /// 物体结构（由 <see cref="DominoFactory"/> 搭建）：
    ///   root  ── Rigidbody(常态 Kinematic) + BoxCollider + 本组件
    ///     └ Visual ── 只做摇摆表现的枢轴，绕底边转
    ///          └ Body ── 立方体网格 + 阵营/颜色材质（无碰撞体）
    /// 摇摆只动 Visual，不碰碰撞体，避免每帧重新 cook 碰撞网格。
    /// </summary>
    public class DominoPiece : HPElement
    {
        // ── 静态属性 ───────────────────────────────────────────────────────
        public int NodeId { get; private set; } = -1;
        public float Weight { get; private set; } = 1f;
        public DominoColor PieceColor { get; private set; } = DominoColor.White;
        public float Height { get; private set; }
        public float Width { get; private set; }
        public float Thickness { get; private set; }
        public float MaxBalance { get; private set; }

        /// <summary>是否是最终牌 T（被推倒即天使胜利）。</summary>
        public bool IsFinal { get; set; }

        /// <summary>金色骨牌（天使技能产物）：被推时无视 1.5 倍规则。</summary>
        public bool IsGolden => PieceColor == DominoColor.Gold;

        /// <summary>紫色（回响）：推方时冲击波 ×2、可越级推动。</summary>
        public bool IsPurple => PieceColor == DominoColor.Purple;

        // ── 运行时状态 ─────────────────────────────────────────────────────
        public DominoState State { get; private set; } = DominoState.Standing;

        /// <summary>双向生命值 B。</summary>
        public float Balance { get; private set; }

        /// <summary>所属路线与槽位（-1 表示不属于任何路线，如金色骨牌）。</summary>
        public int RouteIndex { get; set; } = -1;
        public int SlotIndex { get; set; } = -1;

        /// <summary>倒下方向（XZ 单位向量），倒下后有效。</summary>
        public Vector3 FallDirection { get; private set; } = Vector3.forward;

        // ── 内部引用 ───────────────────────────────────────────────────────
        private Transform _visual;
        private Transform _body;
        internal Transform Body => _body;
        private Renderer _renderer;
        private Rigidbody _rigidbody;
        private BoxCollider _collider;
        private MaterialPropertyBlock _mpb;
        private DominoRuleHandler _handler;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private int _colorPropertyId = -1;
        private Color _baseColor = UnityEngine.Color.white;

        /// <summary>摇摆最大倾角，|B| 到顶时的视觉倾斜。</summary>
        private const float MaxTiltDegree = 12f;

        /// <summary>倒下后多久把刚体收回 Kinematic（策划案 §4.4.1 的硬约束）。</summary>
        private const float DynamicLifeTime = 2.5f;

        /// <summary>凝滞（蓝）减速持续时间。</summary>
        public const float SlowDuration = 3f;

        // ── 初始化 ─────────────────────────────────────────────────────────

        /// <summary>由工厂调用，注入结构引用。</summary>
        public void Bind(Transform visual, Transform body, Renderer renderer, Rigidbody rigidbody, BoxCollider collider)
        {
            _visual = visual;
            _body = body;
            _renderer = renderer;
            _rigidbody = rigidbody;
            _collider = collider;
            _mpb = new MaterialPropertyBlock();
        }

        /// <summary>
        /// 配置一张牌（对象池复用时也会重复调用）。
        /// </summary>
        /// <param name="handler">规则处理器，倒下事件回调它</param>
        /// <param name="nodeId">链条图上的节点编号</param>
        /// <param name="weight">重量</param>
        /// <param name="color">颜色</param>
        public void Setup(DominoRuleHandler handler, int nodeId, float weight, DominoColor color)
        {
            _handler = handler;
            NodeId = nodeId;
            Weight = Mathf.Max(0.05f, weight);
            PieceColor = color;

            Height = DominoSpec.Height(Weight);
            Width = DominoSpec.Width(Weight);
            Thickness = DominoSpec.Thickness(Weight);
            MaxBalance = DominoSpec.MaxBalance(Weight);

            Balance = 0f;
            State = DominoState.Standing;
            m_HP = Mathf.Max(1, Mathf.RoundToInt(MaxBalance));
            m_Belong = 0; // 中立：两个阵营的子弹都打得动

            ApplyShape();
            ApplyColor();

            if (_rigidbody != null)
            {
                if (!_rigidbody.isKinematic)
                {
                    _rigidbody.velocity = Vector3.zero;
                    _rigidbody.angularVelocity = Vector3.zero;
                    _rigidbody.isKinematic = true;
                }
                _rigidbody.mass = Weight;
            }

            if (_visual != null) _visual.localRotation = Quaternion.identity;
            gameObject.SetActive(true);
        }

        internal void ApplyReplica(DominoState state, float balance, Vector3 fallDirection)
        {
            enabled = false;
            _collider.enabled = false;
            _rigidbody.detectCollisions = false;
            State = state;
            Balance = balance;
            FallDirection = fallDirection;
            UpdateWobble();
        }

        private void ApplyShape()
        {
            if (_body != null)
            {
                _body.localPosition = new Vector3(0f, Height * 0.5f, 0f);
                _body.localScale = new Vector3(Width, Height, Thickness);
            }

            if (_collider != null)
            {
                _collider.center = new Vector3(0f, Height * 0.5f, 0f);
                _collider.size = new Vector3(Width, Height, Thickness);
            }
        }

        private void ApplyColor()
        {
            if (_renderer == null) return;

            _baseColor = DominoPalette.Get(PieceColor);
            if (_colorPropertyId < 0)
            {
                Material shared = _renderer.sharedMaterial;
                if (shared != null && shared.HasProperty(BaseColorId)) _colorPropertyId = BaseColorId;
                else _colorPropertyId = ColorId;
            }

            SetRenderColor(_baseColor);
        }

        private void SetRenderColor(Color color)
        {
            if (_renderer == null || _mpb == null) return;
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(_colorPropertyId, color);
            _renderer.SetPropertyBlock(_mpb);
        }

        // ── 每帧 ───────────────────────────────────────────────────────────

        private void Update()
        {
            if (State != DominoState.Standing) return;

            float dt = Time.deltaTime;

            // B 向 0 回复，且不越过 0。
            if (!Mathf.Approximately(Balance, 0f) && Mathf.Abs(Balance) < MaxBalance)
            {
                float recover = DominoSpec.Recover(Weight, DominoRuntime.PlayerScale) * dt;
                if (Mathf.Abs(Balance) <= recover) Balance = 0f;
                else Balance -= Mathf.Sign(Balance) * recover;
            }

            UpdateWobble();

            if (Mathf.Abs(Balance) >= MaxBalance)
            {
                // B >= +Hmax → 倒向反面(-forward)；B <= -Hmax → 倒向正面(+forward)
                Vector3 dir = Balance >= 0f ? -transform.forward : transform.forward;
                Topple(dir, DominoFallCause.Balance);
            }
        }

        /// <summary>摇摆幅度 = |B| / Hmax（策划案 §9）。越接近临界越明显、颜色越亮。</summary>
        private void UpdateWobble()
        {
            if (_visual == null) return;

            float ratio = MaxBalance > 0.0001f ? Balance / MaxBalance : 0f;
            _visual.localRotation = Quaternion.Euler(ratio * MaxTiltDegree, 0f, 0f);

            float glow = Mathf.Abs(ratio);
            if (glow > 0.01f)
            {
                SetRenderColor(Color32.Lerp(_baseColor, UnityEngine.Color.white, glow * 0.75f));
            }
            else
            {
                SetRenderColor(_baseColor);
            }
        }

        // ── 受击 ───────────────────────────────────────────────────────────

        /// <summary>
        /// 重写伤害入口：不扣血，改成推动平衡值 B。
        /// 返回 1 表示「本次命中有效」，子弹随后会被回收（<see cref="IBullet.OnTriggerEnter"/> 的约定）。
        /// </summary>
        public override int TakeDamage(HPElement source, int damage)
        {
            if (State != DominoState.Standing) return 0;

            Vector3 dir = ResolveHitDirection(source);
            ApplyImpulse(dir, damage);
            return 1;
        }

        /// <summary>没有方向信息时（例如脚本直接扣血）按正面命中处理。</summary>
        public override int SetHP(int value)
        {
            if (value >= 0) return m_HP;
            ApplyImpulse(-transform.forward, -value);
            return m_HP;
        }

        /// <summary>
        /// 施加一次带方向的冲击。
        /// ΔB = -damage * dot(飞行方向, 牌面法线)：
        /// 从正面打（方向与法线相反）得到正的 ΔB，从反面打得到负的。
        /// </summary>
        /// <param name="worldDirection">冲击的世界方向（子弹飞行方向 / 冲击波传播方向）</param>
        /// <param name="amount">强度</param>
        public void ApplyImpulse(Vector3 worldDirection, float amount)
        {
            if (State != DominoState.Standing || amount <= 0f) return;

            Vector3 dir = new Vector3(worldDirection.x, 0f, worldDirection.z);
            if (dir.sqrMagnitude < 0.000001f) return;
            dir.Normalize();

            Vector3 normal = transform.forward;
            normal.y = 0f;
            normal.Normalize();

            float delta = -amount * Vector3.Dot(dir, normal);
            if (Mathf.Abs(delta) < 0.0001f) return; // 擦着侧边，只有命中特效

            Balance = Mathf.Clamp(Balance + delta, -MaxBalance, MaxBalance);
            _handler?.OnDominoHit(this, Mathf.Abs(delta) / Mathf.Max(0.0001f, amount));
        }

        /// <summary>把 B 直接归零（绿色「滋养」效果）。</summary>
        public void HealBalance()
        {
            if (State != DominoState.Standing) return;
            Balance = 0f;
            UpdateWobble();
        }

        private static Vector3 ResolveHitDirection(HPElement source)
        {
            if (source == null) return Vector3.forward;

            Rigidbody rb = source.GetComponent<Rigidbody>();
            if (rb != null && rb.velocity.sqrMagnitude > 0.01f) return rb.velocity;
            return source.transform.forward;
        }

        // ── 倒下 ───────────────────────────────────────────────────────────

        /// <summary>
        /// 推倒这张牌。整个倒下结算按策划案 §4.4 的顺序执行：
        /// 动画 → 范围伤害 → 冲击波 → 弹幕 → 链式推倒 → 进入已倒下状态。
        /// </summary>
        /// <param name="direction">倒下方向（XZ）</param>
        /// <param name="cause">触发原因，仅用于日志/统计</param>
        public void Topple(Vector3 direction, DominoFallCause cause)
        {
            if (State != DominoState.Standing) return;

            Vector3 dir = new Vector3(direction.x, 0f, direction.z);
            if (dir.sqrMagnitude < 0.000001f) dir = -transform.forward;
            dir.Normalize();

            FallDirection = dir;
            State = DominoState.Falling;
            Balance = 0f;
            UpdateWobble();

            // 1. 交给物理演出：只有正在倒的这几张切成动态刚体，静止后再切回。
            StartFallPhysics(dir);

            // 2~5. 结算交给规则处理器（它持有 solver / 弹幕 / 玩家列表）。
            _handler?.OnDominoToppled(this, dir, cause);

            StartCoroutine(FreezeAfterFall());
        }

        private void StartFallPhysics(Vector3 dir)
        {
            if (_rigidbody == null) return;

            _rigidbody.isKinematic = false;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            // 在牌顶施力，产生绕底边的力矩，看起来就是被推倒。
            Vector3 top = transform.position + Vector3.up * Height * 0.9f;
            _rigidbody.AddForceAtPosition(dir * Weight * 2.5f, top, ForceMode.Impulse);
        }

        private IEnumerator FreezeAfterFall()
        {
            yield return new WaitForSeconds(DynamicLifeTime);

            if (_rigidbody != null)
            {
                _rigidbody.velocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.isKinematic = true;
            }

            State = DominoState.Fallen;
        }

        /// <summary>被恶魔「蛮力推倒」或规则强制拆除时调用。</summary>
        public void ForceTopple(Vector3 direction, DominoFallCause cause)
        {
            Topple(direction, cause);
        }

        /// <summary>倒下覆盖区域（长 h、宽 w 的矩形）的中心点。</summary>
        public Vector3 GetFallAreaCenter(float lengthScale = 1f)
        {
            return transform.position + FallDirection * (Height * lengthScale * 0.5f) + Vector3.up * (Thickness * 0.5f);
        }

        /// <summary>倒下覆盖区域的半尺寸，供 OverlapBox 使用。</summary>
        public Vector3 GetFallAreaHalfExtents(float lengthScale = 1f)
        {
            return new Vector3(Width * 0.5f, Mathf.Max(0.4f, Thickness), Height * lengthScale * 0.5f);
        }

        /// <summary>倒下覆盖区域的朝向（Z 轴对齐倒向）。</summary>
        public Quaternion GetFallAreaRotation()
        {
            return Quaternion.LookRotation(FallDirection, Vector3.up);
        }

        // ── HPElement 抽象实现 ─────────────────────────────────────────────

        protected override void Destroy()
        {
            // 骨牌不会「被打死」，只会被推倒。这里兜底成一次正面推倒。
            Topple(-transform.forward, DominoFallCause.Balance);
        }

        protected override void Die() { }

        /// <summary>回收进对象池前的清理。</summary>
        public void ResetForPool()
        {
            StopAllCoroutines();
            State = DominoState.Standing;
            Balance = 0f;
            NodeId = -1;
            RouteIndex = -1;
            SlotIndex = -1;
            IsFinal = false;
            _handler = null;

            if (_rigidbody != null)
            {
                if (!_rigidbody.isKinematic)
                {
                    _rigidbody.velocity = Vector3.zero;
                    _rigidbody.angularVelocity = Vector3.zero;
                    _rigidbody.isKinematic = true;
                }
            }

            if (_visual != null) _visual.localRotation = Quaternion.identity;
            transform.rotation = Quaternion.identity;
            gameObject.SetActive(false);
        }
    }

    /// <summary>骨牌倒下的触发原因，用于日志与规则区分。</summary>
    public enum DominoFallCause
    {
        /// <summary>平衡值触顶（被打倒）。</summary>
        Balance = 0,

        /// <summary>被上一张牌压倒（链式）。</summary>
        Chain = 1,

        /// <summary>恶魔的「蛮力推倒」技能。</summary>
        DemonPush = 2,

        /// <summary>连通后由规则驱动的连锁演出。</summary>
        Cascade = 3,

        /// <summary>冲击波推倒。</summary>
        Shockwave = 4,
    }

    /// <summary>骨牌颜色 → 显示颜色。</summary>
    public static class DominoPalette
    {
        private static readonly Dictionary<DominoColor, Color> Map = new Dictionary<DominoColor, Color>
        {
            { DominoColor.White,  new Color(0.92f, 0.92f, 0.88f) },
            { DominoColor.Red,    new Color(0.86f, 0.22f, 0.20f) },
            { DominoColor.Blue,   new Color(0.24f, 0.45f, 0.90f) },
            { DominoColor.Green,  new Color(0.28f, 0.76f, 0.36f) },
            { DominoColor.Purple, new Color(0.60f, 0.30f, 0.85f) },
            { DominoColor.Gold,   new Color(1.00f, 0.82f, 0.25f) },
        };

        public static Color Get(DominoColor color)
            => Map.TryGetValue(color, out Color c) ? c : Color.white;
    }
}
