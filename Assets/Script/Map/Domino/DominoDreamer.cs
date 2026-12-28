using System.Collections.Generic;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>一条路线的运行时状态：反解结果 + 每个槽位当前占用情况 + 被拆记录。</summary>
    public class DominoRouteRuntime
    {
        public int index;
        public DominoRoute route;
        public DominoRoutePlan plan;

        /// <summary>槽位占用表，null = 空缺（初始未放置，或牌已被推倒/拆掉）。</summary>
        public DominoPiece[] occupancy;

        /// <summary>每个槽位在保护窗口内被摧毁的次数（§11.3 防恶魔卡死）。</summary>
        public int[] destroyCount;

        /// <summary>每个槽位最近一次被摧毁的时刻。</summary>
        public float[] lastDestroyTime;

        /// <summary>槽位被跳过（保护中）到什么时候。</summary>
        public float[] skipUntil;

        public int SlotCount => plan != null ? plan.SlotCount : 0;

        public bool Feasible => plan != null && plan.feasible && plan.SlotCount > 0;

        public void Allocate()
        {
            int n = SlotCount;
            occupancy = new DominoPiece[n];
            destroyCount = new int[n];
            lastDestroyTime = new float[n];
            skipUntil = new float[n];
        }

        public bool IsFull()
        {
            for (int i = 0; i < occupancy.Length; i++)
            {
                if (occupancy[i] == null) return false;
            }

            return true;
        }
    }

    /// <summary>
    /// 做梦人（环境 AI，策划案 §5）。
    ///
    /// 它是牌阵的「生产者」：每 <c>placeInterval</c> 秒沿当前活跃路线放一张牌。
    ///   1. 优先补最靠近起点的缺口（被恶魔拆掉的槽位）；
    ///   2. 没有缺口就往路线末端放下一张；
    ///   3. 路线铺满仍未连通 → 判死链，换下一条路线；
    ///   4. 场上未倒骨牌数达到上限时暂停放牌。
    ///
    /// 为了防止「恶魔反复拆第一张就能无限拖延」（§11.3 风险），
    /// 同一槽位在保护窗口内被摧毁超过阈值次数后会被临时跳过，先铺后面的。
    ///
    /// 本体只负责**决策与表现**，真正的生成/入图交给 <see cref="DominoRuleHandler"/>。
    /// </summary>
    public class DominoDreamer : MonoBehaviour
    {
        [Tooltip("放牌间隔（秒）。难度：简单 5 / 普通 4 / 困难 3。")]
        public float placeInterval = 4f;

        [Tooltip("同一槽位被反复摧毁的保护窗口（秒）。")]
        public float protectWindow = 20f;

        [Tooltip("保护窗口内被摧毁多少次后临时跳过该槽位。")]
        public int protectThreshold = 3;

        private DominoRuleHandler _handler;
        private readonly List<DominoRouteRuntime> _routes = new List<DominoRouteRuntime>();
        private int _activeIndex = -1;
        private float _timer;
        private Transform _hand;
        private Vector3 _handHome;
        private Vector3 _handTarget;
        private float _handAnim = 1f;

        public IReadOnlyList<DominoRouteRuntime> Routes => _routes;
        internal Transform Hand => _hand;
        public int ActiveIndex => _activeIndex;
        public DominoRouteRuntime ActiveRoute =>
            _activeIndex >= 0 && _activeIndex < _routes.Count ? _routes[_activeIndex] : null;

        /// <summary>本局累计放下的牌数，供 HUD 显示。</summary>
        public int PlacedCount { get; private set; }

        /// <summary>所有路线都铺满/不可行却仍未连通，做梦人已经停止放牌。HUD 与日志用。</summary>
        public bool Stalled { get; private set; }

        public void Initialize(DominoRuleHandler handler, List<DominoRoute> routes, float finalWeight, float pushRatio)
        {
            _handler = handler;
            _routes.Clear();

            for (int i = 0; i < routes.Count; i++)
            {
                DominoRoutePlan plan = DominoRoutePlanner.Plan(routes[i], finalWeight, pushRatio, 1000 + i);
                DominoRouteRuntime runtime = new DominoRouteRuntime
                {
                    index = i,
                    route = routes[i],
                    plan = plan,
                };
                runtime.Allocate();
                _routes.Add(runtime);

                Debug.Log($"[DominoDreamer] 路线 {routes[i].routeName}（长 {plan.routeLength:F1}）：{plan.message}");
            }

            _activeIndex = FindNextFeasibleRoute(-1);
            _timer = 0f;
            PlacedCount = 0;
            Stalled = false;

            if (_activeIndex < 0)
            {
                Debug.LogError("[DominoDreamer] 没有任何一条可行路线，做梦人将无法铺牌。请检查路线长度与 growthMax。");
            }
        }

        /// <summary>建一个简单的「做梦人」形象与放牌用的手，纯代码，无美术依赖。</summary>
        public void BuildVisual(Vector3 seatPosition, float tableY)
        {
            transform.position = seatPosition;

            GameObject bodyGo = WhiteBoxPrimitive.Create(PrimitiveType.Capsule, new Color(0.42f, 0.45f, 0.58f));
            bodyGo.name = "DreamerBody";
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, 6f, 0f);
            bodyGo.transform.localScale = new Vector3(5f, 6f, 5f);
            Object.Destroy(bodyGo.GetComponent<Collider>());

            GameObject headGo = WhiteBoxPrimitive.Create(PrimitiveType.Sphere, new Color(0.85f, 0.76f, 0.66f));
            headGo.name = "DreamerHead";
            headGo.transform.SetParent(transform, false);
            headGo.transform.localPosition = new Vector3(0f, 14f, 0f);
            headGo.transform.localScale = Vector3.one * 4.5f;
            Object.Destroy(headGo.GetComponent<Collider>());

            var nightcap = Resources.Load<GameObject>("Prefab/Map/DominoMaterials/Clockwork/Sleeper");
            if (nightcap != null) Instantiate(nightcap, transform, false);

            GameObject handGo = WhiteBoxPrimitive.Create(PrimitiveType.Sphere, new Color(0.9f, 0.8f, 0.7f));
            handGo.name = "DreamerHand";
            Object.Destroy(handGo.GetComponent<Collider>());
            handGo.transform.localScale = Vector3.one * 1.6f;
            _hand = handGo.transform;
            _handHome = seatPosition + Vector3.up * (tableY + 6f);
            _hand.position = _handHome;
            _handTarget = _handHome;
        }

        /// <summary>每帧由规则处理器驱动（不是 Unity Update，保持与地图逻辑帧一致）。</summary>
        public void Tick(float deltaTime, int standingCount, int dominoMax, bool chainConnected)
        {
            AnimateHand(deltaTime);

            if (_handler == null || _activeIndex < 0) return;
            if (chainConnected) return;                 // 连通后不再放牌，进入纯演出
            if (standingCount >= dominoMax) return;     // §5.3.4 数量硬上限

            _timer += deltaTime;
            if (_timer < placeInterval) return;
            _timer = 0f;

            PlaceOnce();
        }

        private void PlaceOnce()
        {
            DominoRouteRuntime route = ActiveRoute;
            if (route == null || !route.Feasible)
            {
                SwitchRoute();
                return;
            }

            int slot = FindGapSlot(route);
            if (slot < 0)
            {
                // 全部铺满仍未连通 → 死链，换下一条路线。
                SwitchRoute();
                return;
            }

            DominoPiece piece = _handler.SpawnRouteDomino(route, slot);
            if (piece == null) return;

            PlacedCount++;
            ReachHand(piece.transform.position);
        }

        /// <summary>
        /// 找要放的槽位：优先补最靠近起点的空缺；被反复拆的槽位在保护期内跳过。
        /// 全部空缺都在保护期内时，退回补最前面那个，保证做梦人不会完全停摆。
        /// </summary>
        private int FindGapSlot(DominoRouteRuntime route)
        {
            int fallback = -1;
            float now = Time.time;

            for (int i = 0; i < route.occupancy.Length; i++)
            {
                if (route.occupancy[i] != null) continue;
                if (fallback < 0) fallback = i;
                if (now < route.skipUntil[i]) continue;
                return i;
            }

            return fallback;
        }

        private void SwitchRoute()
        {
            int next = FindNextFeasibleRoute(_activeIndex);
            if (next < 0 || next == _activeIndex)
            {
                // 所有路线都铺满/不可行却还没连通：做梦人从这里开始彻底停摆。
                // 以前这里一声不响，玩家只看到「牌不再增加，然后倒计时走完」，
                // 完全不知道是阵型断了，所以必须喊一次。
                if (!Stalled)
                {
                    Stalled = true;
                    Debug.LogWarning($"[DominoDreamer] 路线 {_activeIndex} 已铺满但链条仍未连通，" +
                                     "且没有其他可行路线可切——做梦人停止放牌。" +
                                     "请在阵型编辑器里检查这条路线的可行性（大概率断在某个急拐角）。");
                }

                return;
            }

            Debug.Log($"[DominoDreamer] 路线 {_activeIndex} 判为死链，切换到路线 {next}。");
            _activeIndex = next;
            Stalled = false;
        }

        private int FindNextFeasibleRoute(int from)
        {
            if (_routes.Count == 0) return -1;

            for (int step = 1; step <= _routes.Count; step++)
            {
                int idx = ((from + step) % _routes.Count + _routes.Count) % _routes.Count;
                if (_routes[idx].Feasible) return idx;
            }

            return -1;
        }

        /// <summary>某个槽位上的牌没了，登记一次并按需要触发保护。</summary>
        public void NotifySlotCleared(DominoRouteRuntime route, int slot)
        {
            if (route == null || slot < 0 || slot >= route.occupancy.Length) return;

            route.occupancy[slot] = null;

            float now = Time.time;
            if (now - route.lastDestroyTime[slot] > protectWindow)
            {
                route.destroyCount[slot] = 0;
            }

            route.lastDestroyTime[slot] = now;
            route.destroyCount[slot]++;

            if (route.destroyCount[slot] >= protectThreshold)
            {
                route.skipUntil[slot] = now + protectWindow;
                route.destroyCount[slot] = 0;
            }
        }

        // ── 手的放牌动画 ───────────────────────────────────────────────────

        private void ReachHand(Vector3 target)
        {
            _handTarget = target + Vector3.up * 2f;
            _handAnim = 0f;
        }

        private void AnimateHand(float deltaTime)
        {
            if (_hand == null) return;

            _handAnim = Mathf.Min(1f, _handAnim + deltaTime * 1.6f);
            // 0 → 0.5 伸手过去，0.5 → 1 收回来。
            Vector3 target = _handAnim < 0.5f
                ? Vector3.Lerp(_handHome, _handTarget, _handAnim * 2f)
                : Vector3.Lerp(_handTarget, _handHome, (_handAnim - 0.5f) * 2f);
            _hand.position = Vector3.Lerp(_hand.position, target, deltaTime * 10f);
        }
    }
}
