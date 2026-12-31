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
        private DominoDealerView _view;
        private Vector3 _approachStart;
        private Quaternion _approachRotation;
        private Vector3 _releasePoint;
        private Quaternion _releaseRotation;
        private float _returnTime;
        private bool _reaching;
        private Vector3 _approachTarget;
        private float _approachFrom;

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

        public void BuildVisual(Vector3 seatPosition, float tableY)
        {
            seatPosition.y = tableY;
            transform.position = seatPosition;
            _handHome = seatPosition + new Vector3(-4.6f, 3.8f, -3f);
            _hand = new GameObject("GripTarget").transform;
            _hand.SetParent(transform, false);
            _hand.SetPositionAndRotation(_handHome, Quaternion.Euler(28f, 0f, 0f));
            _view = gameObject.AddComponent<DominoDealerView>();
            _view.Bind(_hand);
        }

        /// <summary>每帧由规则处理器驱动（不是 Unity Update，保持与地图逻辑帧一致）。</summary>
        public void Tick(float deltaTime, int standingCount, int dominoMax, bool chainConnected)
        {
            if (_handler == null || _activeIndex < 0 || chainConnected || standingCount >= dominoMax)
            {
                Retract(deltaTime);
                return;
            }

            _timer += deltaTime;
            if (_timer < placeInterval)
            {
                float lead = Mathf.Min(.82f, placeInterval * .48f);
                var route = ActiveRoute;
                float left = placeInterval - _timer;
                if (left < lead && route != null && route.Feasible)
                {
                    int index = FindGapSlot(route);
                    if (index >= 0)
                    {
                        var slot = route.plan.slots[index];
                        var top = slot.position;
                        top.y = DominoRuntime.TableY + DominoSpec.Height(slot.weight);
                        Approach(top, slot.forward, 1f - left / lead);
                        return;
                    }
                }
                Retract(deltaTime);
                return;
            }
            _timer = 0f;
            PlaceOnce();
            BeginReturn();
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
            Approach(piece.transform.position + Vector3.up * piece.Height, piece.transform.forward, 1f);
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

        internal void ApplyHandPose(Vector3 position, Quaternion rotation)
        {
            _hand.SetPositionAndRotation(position, rotation);
            _view.SampleRemotePose();
        }

        private void Approach(Vector3 top, Vector3 forward, float progress)
        {
            if (_hand == null) return;
            if (!_reaching || !_approachTarget.Equals(top))
            {
                _approachStart = _hand.position;
                _approachRotation = _hand.rotation;
                _approachTarget = top;
                _approachFrom = _reaching || progress > .25f ? progress : 0f;
            }
            if (progress < 1f)
                progress = (progress - _approachFrom) / Mathf.Max(.0001f, 1f - _approachFrom);
            _reaching = true;
            _returnTime = 0f;
            forward.y = 0f;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            if (yaw > 90f) yaw -= 180f;
            if (yaw < -90f) yaw += 180f;
            float reach = Mathf.SmoothStep(0f, 1f, progress / .82f);
            float lift = Mathf.SmoothStep(0f, 1f, progress / .32f);
            float lower = Mathf.SmoothStep(0f, 1f, (progress - .65f) / .35f);
            var grip = Vector3.Lerp(_approachStart, top, reach);
            grip.y = Mathf.Lerp(Mathf.Lerp(_approachStart.y, Mathf.Max(9.6f, top.y + 2f), lift), top.y, lower);
            var facing = Quaternion.Euler(0f, yaw * reach, 0f);
            _hand.SetPositionAndRotation(grip, Quaternion.Slerp(_approachRotation, facing, lift));
        }

        private void BeginReturn()
        {
            if (!_reaching || _hand == null) return;
            _reaching = false;
            _releasePoint = _hand.position;
            _releaseRotation = _hand.rotation;
            _returnTime = Mathf.Clamp(placeInterval * .45f, .06f, .76f);
        }

        private void Retract(float delta)
        {
            BeginReturn();
            if (_returnTime <= 0f || _hand == null) return;
            _returnTime = Mathf.Max(0f, _returnTime - delta);
            float t = 1f - _returnTime / Mathf.Clamp(placeInterval * .45f, .06f, .76f);
            float release = Mathf.SmoothStep(0f, 1f, t / .17f);
            float rise = Mathf.SmoothStep(0f, 1f, (t - .1f) / .3f);
            float withdraw = Mathf.SmoothStep(0f, 1f, (t - .29f) / .71f);
            var point = Vector3.Lerp(_releasePoint, _handHome, withdraw);
            point.y = Mathf.Lerp(Mathf.Lerp(_releasePoint.y, Mathf.Max(9.6f, _releasePoint.y + 2f), rise),
                _handHome.y, Mathf.SmoothStep(0f, 1f, (t - .67f) / .33f));
            var rotation = Quaternion.Slerp(_releaseRotation, Quaternion.identity, withdraw);
            _hand.SetPositionAndRotation(point, rotation * Quaternion.Euler(28f * release, 0f, 0f));
        }
    }
}
