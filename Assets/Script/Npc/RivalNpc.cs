using Script.Charactor;
using UnityEngine;

namespace Script.Npc
{
    /// <summary>
    /// 通用「对抗 NPC」基类：单人局里顶替对手玩家的位置。
    ///
    /// 本工程的 <c>CharacterSystem</c> 一局只实例化一个角色，没有联机也就没有对手，
    /// 玩家往往站着不动也能赢。这个基类就是给每张地图补一个可被击杀、会重生的对手用的。
    ///
    /// 基类只管**所有对手都一样的那部分**：
    ///   * 出生落位、血量与阵营、被打死后延迟重生（死亡期间只隐身，不销毁）；
    ///   * 锁定目标的节流（每 <see cref="retargetInterval"/> 秒才重新挑一次，避免抖动）；
    ///   * 走到站位点、平滑面向目标；
    ///   * <see cref="Tick"/> 由地图规则处理器按逻辑帧驱动，**不走 Unity Update**，
    ///     这样调试时把 <c>enabled</c> 关掉就能整只停掉。
    ///
    /// 「打谁」「靠近了要干什么」是每张地图自己的玩法，交给子类：
    ///   <see cref="AcquireTarget"/> / <see cref="IsTargetValid"/> / <see cref="OnEngage"/>。
    ///
    /// 泛型参数 <typeparamref name="TTarget"/> 是这张地图的攻击目标类型（骨牌、蟑螂、玩家……），
    /// 子类写成非泛型的具体类（如 <c>class FooRival : RivalNpc&lt;FooPiece&gt;</c>）后
    /// Unity 照常序列化基类上的公开字段。
    /// </summary>
    public abstract class RivalNpc<TTarget> : HPElement where TTarget : Component
    {
        [Tooltip("移动速度。")]
        public float moveSpeed = 5.5f;

        [Tooltip("进入交战（开火/施压）的距离。也用来推算站位点的远近。")]
        public float fireRange = 7f;

        [Tooltip("被击倒后多久重生。<= 0 表示不重生。")]
        public float respawnDelay = 8f;

        [Tooltip("最大生命值。")]
        public int maxHp = 60;

        [Tooltip("重新挑目标的间隔（秒）。")]
        public float retargetInterval = 3f;

        [Tooltip("到站位点多近算站好了（平方距离阈值），避免原地抽搐。")]
        public float arriveTolerance = 0.6f;

        private Vector3 _spawnPoint;
        private float _retargetTimer;
        private float _respawnTimer;

        /// <summary>是否还活着。假死期间为 false，此时不选目标、不移动。</summary>
        public bool IsAlive { get; private set; } = true;

        /// <summary>当前锁定的目标。子类通常只在 <see cref="OnEngage"/> 里用它。</summary>
        protected TTarget Target { get; private set; }

        /// <summary>出生点，重生会回到这里。</summary>
        protected Vector3 SpawnPoint => _spawnPoint;

        /// <summary>
        /// 放到场上：落位 + 建外观 + 设阵营血量。
        /// 子类的 Bind/Setup 里注入完自己的地图引用后调用它。
        /// </summary>
        /// <param name="spawnPoint">出生点（也是重生点）</param>
        /// <param name="belong">阵营编号，决定谁的子弹打得动它</param>
        /// <param name="visual">白盒外观参数，null 则用默认</param>
        public void Spawn(Vector3 spawnPoint, int belong, NpcVisualSpec visual = null)
        {
            _spawnPoint = spawnPoint;
            m_Belong = belong;
            m_HP = maxHp;
            IsAlive = true;
            Target = null;
            _retargetTimer = 0f;

            transform.position = spawnPoint;
            NpcVisualBuilder.Build(transform, visual ?? new NpcVisualSpec());
        }

        /// <summary>由规则处理器按地图逻辑帧驱动。</summary>
        public void Tick(float deltaTime)
        {
            // 直接调用而不是走 Update，所以要自己尊重 enabled——
            // 调试/测试时把对手关掉，靠的就是这一行。
            if (!enabled) return;

            if (!IsAlive)
            {
                if (respawnDelay <= 0f) return;
                _respawnTimer -= deltaTime;
                if (_respawnTimer <= 0f) Respawn();
                return;
            }

            if (IsSuspended) return;

            _retargetTimer -= deltaTime;
            if (!IsTargetValid(Target) || _retargetTimer <= 0f)
            {
                Target = AcquireTarget();
                _retargetTimer = Mathf.Max(0.1f, retargetInterval);
            }

            if (!IsTargetValid(Target)) return;

            MoveToStandPoint(Target, deltaTime);
            FaceTarget(Target, deltaTime);
            OnEngage(Target, PlanarDistance(transform.position, Target.transform.position), deltaTime);
        }

        // ── 子类要实现 / 可覆盖的部分 ──────────────────────────────────────

        /// <summary>挑一个新目标。没有可打的返回 null。</summary>
        protected abstract TTarget AcquireTarget();

        /// <summary>靠近目标后每帧做什么：开火、施压、放技能……</summary>
        /// <param name="target">当前目标</param>
        /// <param name="planarDistance">与目标的水平距离（忽略 Y）</param>
        protected abstract void OnEngage(TTarget target, float planarDistance, float deltaTime);

        /// <summary>目标是否还值得打。默认只判空与激活，需要判状态的地图自己覆盖。</summary>
        protected virtual bool IsTargetValid(TTarget target)
        {
            return target != null && target.gameObject.activeInHierarchy;
        }

        /// <summary>是否暂停行动（例如结算演出已经锁定胜负，NPC 不必再挣扎）。</summary>
        protected virtual bool IsSuspended => false;

        /// <summary>
        /// 站位点。默认站到目标**朝向轴**上、自己当前更近的那一侧，
        /// 距离取 fireRange 的 0.6 倍——正对目标正面/背面，命中角度系数最高。
        /// 需要绕侧翼、保持距离等打法的地图自己覆盖。
        /// </summary>
        protected virtual Vector3 ComputeStandPoint(TTarget target)
        {
            Vector3 axis = target.transform.forward;
            axis.y = 0f;
            if (axis.sqrMagnitude < 0.0001f) axis = Vector3.forward;
            axis.Normalize();

            Vector3 toSelf = transform.position - target.transform.position;
            toSelf.y = 0f;
            float side = Vector3.Dot(toSelf, axis) >= 0f ? 1f : -1f;

            Vector3 stand = target.transform.position + axis * side * (fireRange * 0.6f);
            stand.y = transform.position.y;
            return stand;
        }

        /// <summary>被击倒时的额外表现/日志。</summary>
        protected virtual void OnDefeated() { }

        /// <summary>重生完成时的额外处理。</summary>
        protected virtual void OnRespawned() { }

        /// <summary>丢掉当前目标，下一帧立刻重挑。放完技能后常用。</summary>
        protected void DropTarget()
        {
            Target = null;
            _retargetTimer = 0f;
        }

        // ── 内部 ──────────────────────────────────────────────────────────

        private void MoveToStandPoint(TTarget target, float deltaTime)
        {
            Vector3 toStand = ComputeStandPoint(target) - transform.position;
            toStand.y = 0f;
            if (toStand.sqrMagnitude <= arriveTolerance * arriveTolerance) return;

            transform.position += toStand.normalized * moveSpeed * deltaTime;
        }

        private void FaceTarget(TTarget target, float deltaTime)
        {
            Vector3 look = target.transform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude < 0.0001f) return;

            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(look.normalized, Vector3.up), deltaTime * 6f);
        }

        private static float PlanarDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private void Respawn()
        {
            IsAlive = true;
            m_HP = maxHp;
            Target = null;
            _retargetTimer = 0f;
            transform.position = _spawnPoint;
            NpcVisualBuilder.SetVisible(transform, true);
            OnRespawned();
        }

        // ── HPElement ─────────────────────────────────────────────────────

        /// <summary>血量归零：不销毁，只进入假死并起重生计时，保证地图始终有对抗方。</summary>
        protected override void Destroy()
        {
            if (!IsAlive) return;

            IsAlive = false;
            _respawnTimer = respawnDelay;
            Target = null;
            NpcVisualBuilder.SetVisible(transform, false);
            OnDefeated();
        }

        protected override void Die() { }
    }
}
