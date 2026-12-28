using System.Collections.Generic;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 推倒链判定器（策划案 §6）。纯 C# 类，无 MonoBehaviour，可 EditMode 单测。
    ///
    /// 问题模型：节点 = 场上每一张未倒下的骨牌；有向边 i→j = 「i 倒下能把 j 推倒」；
    /// 要判定的是 **起始牌 S 是否可达最终牌 T**。
    ///
    /// 性能约定（对应 §6.5）：
    ///   * 事件驱动：只在「放牌」后调 <see cref="AddNode"/>，绝不每帧全量重算。
    ///   * 空间网格：<see cref="DominoGrid"/> 把建边从 O(n²) 降到 O(n·k)。
    ///   * 增量建边：新增牌只算自己的出边与入边，已有边不动。
    ///   * 双向可达集：维护 Reach_S / Reach_T，加边后只做增量 BFS；
    ///     连通的充要条件是 Reach_S ∩ Reach_T ≠ ∅。
    ///   * 删节点（牌倒下 / 被恶魔拆掉）才需要全量重建两个集合，且删节点不可能
    ///     让原本不通的链变通，所以频率极低。
    /// </summary>
    public class DominoChainSolver
    {
        /// <summary>图上的一张牌。半径、朝向等在创建时算好并缓存，检测循环里不碰 Transform。</summary>
        public class Node
        {
            public int id;

            /// <summary>牌底中心（世界坐标，只用 XZ）。</summary>
            public Vector3 position;

            /// <summary>牌面法线（XZ 平面，已归一化）。牌沿 ±forward 倒下。</summary>
            public Vector3 forward;

            /// <summary>forward 绕 Y 轴的右手方向，缓存避免每次 Cross。</summary>
            public Vector3 right;

            public float weight;
            public float height;
            public float width;

            /// <summary>金色骨牌：作为被推方时无视 1.5 倍规则。</summary>
            public bool isGolden;

            /// <summary>紫色（回响）：作为推方时可越级推动更重的牌。</summary>
            public bool isPurple;

            /// <summary>是否还站着。倒下 / 被移除后置 false，不再参与链条计算。</summary>
            public bool alive = true;

            /// <summary>运行时挂接的对象（DominoPiece），求解器本身不关心其类型。</summary>
            public object owner;

            public readonly List<int> outEdges = new List<int>(8);
            public readonly List<int> inEdges = new List<int>(8);
        }

        private readonly Dictionary<int, Node> _nodes = new Dictionary<int, Node>();
        private readonly DominoGrid _grid;
        private readonly HashSet<int> _reachS = new HashSet<int>();
        private readonly HashSet<int> _reachT = new HashSet<int>();
        private readonly Queue<int> _bfs = new Queue<int>();
        private readonly List<int> _neighborBuffer = new List<int>(64);

        private int _startId = -1;
        private int _targetId = -1;

        /// <summary>推倒的重量倍率阈值。</summary>
        public float pushRatio = DominoSpec.PushRatio;

        /// <summary>建边时的查询半径上界：最大牌高 + 最大牌宽的一半。</summary>
        private readonly float _queryRadius;

        public DominoChainSolver(float cellSize = 0f)
        {
            float cell = cellSize > 0f ? cellSize : DominoSpec.MaxHeight;
            _grid = new DominoGrid(cell);
            _queryRadius = DominoSpec.MaxHeight + DominoSpec.MaxWidth * 0.5f;
        }

        public IEnumerable<Node> Nodes => _nodes.Values;
        public int NodeCount => _nodes.Count;
        public int StartId => _startId;
        public int TargetId => _targetId;

        /// <summary>链条是否已连通：Reach_S ∩ Reach_T ≠ ∅。</summary>
        public bool IsConnected { get; private set; }

        public Node GetNode(int id) => _nodes.TryGetValue(id, out Node n) ? n : null;
        public bool IsInReachS(int id) => _reachS.Contains(id);
        public bool IsInReachT(int id) => _reachT.Contains(id);

        public void Clear()
        {
            _nodes.Clear();
            _grid.Clear();
            _reachS.Clear();
            _reachT.Clear();
            _startId = -1;
            _targetId = -1;
            IsConnected = false;
        }

        /// <summary>指定起始牌 S。会触发一次可达集重建。</summary>
        public void SetStart(int id)
        {
            _startId = id;
            RebuildReachSets();
        }

        /// <summary>指定最终牌 T。会触发一次可达集重建。</summary>
        public void SetTarget(int id)
        {
            _targetId = id;
            RebuildReachSets();
        }

        /// <summary>
        /// 加入一张新牌，只计算它自己的出边与入边，再做增量可达集扩张。
        /// 这是**唯一**会让原本不通的链变通的操作，也是唯一需要重算的时机。
        /// </summary>
        public Node AddNode(int id, Vector3 position, Vector3 forward, float weight,
            float height, float width, bool isGolden = false, bool isPurple = false, object owner = null)
        {
            if (_nodes.ContainsKey(id))
            {
                RemoveNode(id);
            }

            Vector3 f = new Vector3(forward.x, 0f, forward.z);
            f = f.sqrMagnitude < 0.000001f ? Vector3.forward : f.normalized;

            Node node = new Node
            {
                id = id,
                position = position,
                forward = f,
                right = Vector3.Cross(Vector3.up, f).normalized,
                weight = weight,
                height = height,
                width = width,
                isGolden = isGolden,
                isPurple = isPurple,
                alive = true,
                owner = owner,
            };

            _nodes[id] = node;
            _grid.Insert(id, position);

            BuildEdgesFor(node);
            ExpandReachSetsAfterAdd(node);
            return node;
        }

        /// <summary>
        /// 移除一张牌（倒下 / 被拆掉）。删节点不可能让原本不通的链变通，
        /// 所以只需要把两个可达集全量重建一次即可，不必立刻重新建边。
        /// </summary>
        public void RemoveNode(int id)
        {
            if (!_nodes.TryGetValue(id, out Node node)) return;

            foreach (int to in node.outEdges)
            {
                if (_nodes.TryGetValue(to, out Node t)) t.inEdges.Remove(id);
            }

            foreach (int from in node.inEdges)
            {
                if (_nodes.TryGetValue(from, out Node f)) f.outEdges.Remove(id);
            }

            node.alive = false;
            _nodes.Remove(id);
            _grid.Remove(id);
            RebuildReachSets();
        }

        /// <summary>
        /// 从 S 出发到 T 的一条实际推倒路径（BFS，最短跳数）。
        /// 连通判定通过后调用，用来播放连锁演出。未连通时返回 null。
        /// </summary>
        public List<int> FindPath()
        {
            if (!_nodes.ContainsKey(_startId) || !_nodes.ContainsKey(_targetId)) return null;

            Dictionary<int, int> parent = new Dictionary<int, int> { { _startId, -1 } };
            _bfs.Clear();
            _bfs.Enqueue(_startId);

            while (_bfs.Count > 0)
            {
                int cur = _bfs.Dequeue();
                if (cur == _targetId)
                {
                    List<int> path = new List<int>();
                    int walk = cur;
                    while (walk != -1)
                    {
                        path.Add(walk);
                        walk = parent[walk];
                    }

                    path.Reverse();
                    return path;
                }

                if (!_nodes.TryGetValue(cur, out Node node)) continue;
                foreach (int next in node.outEdges)
                {
                    if (parent.ContainsKey(next)) continue;
                    parent[next] = cur;
                    _bfs.Enqueue(next);
                }
            }

            return null;
        }

        /// <summary>
        /// 单步可推判定（策划案 §6.2）。三个条件同时满足才成立：
        /// 重量条件、触碰条件、目标尚未倒下。
        /// </summary>
        public bool CanPush(Node from, Node to)
        {
            if (from == null || to == null || from == to) return false;
            if (!from.alive || !to.alive) return false;

            if (!DominoSpec.CanPushByWeight(from.weight, to.weight, to.isGolden, from.isPurple))
            {
                return false;
            }

            return CanReach(from, to);
        }

        /// <summary>
        /// 触碰条件：牌 i 倒下后能不能碰到牌 j。
        ///
        /// 策划案给的简化式是「distance &lt;= h_i + w_j*0.5 且 j 在 i 的正/反倒向半平面内」。
        /// 这里进一步用**扫掠矩形**代替圆形近似：牌 i 倒下会覆盖一块
        /// 「沿倒向长 h_i、垂直方向宽 w_i」的矩形，只有落进这块矩形（再加上 j 自身半宽）
        /// 的牌才真的会被压到。圆形近似会把侧后方的牌误判成能推，链条会连出斜向的假边。
        /// </summary>
        public static bool CanReach(Node from, Node to)
        {
            return CanReach(from.position, from.forward, from.height, from.width, to.position, to.width);
        }

        /// <summary>
        /// 触碰条件的裸几何版本，供路线规划期（还没有 Node 的时候）复用。
        ///
        /// 拐角画得太急时，下一张牌会落在倒向的**侧面**而不是前方，
        /// lateral 一旦超过两张牌的半宽之和这条边就不存在——牌摆得再满链条也断在这里。
        /// 所以编辑期必须用同一套判定预检，不能等到运行时才发现推不过去。
        /// </summary>
        public static bool CanReach(Vector3 fromPosition, Vector3 fromForward, float fromHeight, float fromWidth,
            Vector3 toPosition, float toWidth)
        {
            Vector3 v = toPosition - fromPosition;
            v.y = 0f;

            Vector3 forward = new Vector3(fromForward.x, 0f, fromForward.z).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);

            float along = Mathf.Abs(Vector3.Dot(v, forward));
            float lateral = Mathf.Abs(Vector3.Dot(v, right));

            if (along > fromHeight + toWidth * 0.5f) return false;
            if (lateral > (fromWidth + toWidth) * 0.5f) return false;

            // 完全重叠（同一位置）视为无效边。
            return v.sqrMagnitude > 0.0001f;
        }

        // ── 内部：建边与可达集 ────────────────────────────────────────────

        private void BuildEdgesFor(Node node)
        {
            _neighborBuffer.Clear();
            _neighborBuffer.AddRange(_grid.Query(node.position, _queryRadius));

            foreach (int otherId in _neighborBuffer)
            {
                if (otherId == node.id) continue;
                if (!_nodes.TryGetValue(otherId, out Node other)) continue;

                if (CanPush(node, other) && !node.outEdges.Contains(otherId))
                {
                    node.outEdges.Add(otherId);
                    other.inEdges.Add(node.id);
                }

                if (CanPush(other, node) && !other.outEdges.Contains(node.id))
                {
                    other.outEdges.Add(node.id);
                    node.inEdges.Add(otherId);
                }
            }
        }

        /// <summary>
        /// 增量扩张可达集（§6.5.4）。新牌只可能通过两条途径影响连通性：
        /// 有一条入边来自 Reach_S（于是新牌进 Reach_S 并向后扩），
        /// 或有一条出边指向 Reach_T（于是新牌进 Reach_T 并向前扩）。
        /// </summary>
        private void ExpandReachSetsAfterAdd(Node node)
        {
            bool inS = node.id == _startId;
            if (!inS)
            {
                foreach (int from in node.inEdges)
                {
                    if (_reachS.Contains(from)) { inS = true; break; }
                }
            }

            if (inS) ExpandForward(node.id);

            bool inT = node.id == _targetId;
            if (!inT)
            {
                foreach (int to in node.outEdges)
                {
                    if (_reachT.Contains(to)) { inT = true; break; }
                }
            }

            if (inT) ExpandBackward(node.id);

            UpdateConnected();
        }

        private void ExpandForward(int seed)
        {
            if (!_reachS.Add(seed)) return;

            _bfs.Clear();
            _bfs.Enqueue(seed);
            while (_bfs.Count > 0)
            {
                int cur = _bfs.Dequeue();
                if (!_nodes.TryGetValue(cur, out Node node)) continue;
                foreach (int next in node.outEdges)
                {
                    if (_reachS.Add(next)) _bfs.Enqueue(next);
                }
            }
        }

        private void ExpandBackward(int seed)
        {
            if (!_reachT.Add(seed)) return;

            _bfs.Clear();
            _bfs.Enqueue(seed);
            while (_bfs.Count > 0)
            {
                int cur = _bfs.Dequeue();
                if (!_nodes.TryGetValue(cur, out Node node)) continue;
                foreach (int prev in node.inEdges)
                {
                    if (_reachT.Add(prev)) _bfs.Enqueue(prev);
                }
            }
        }

        private void RebuildReachSets()
        {
            _reachS.Clear();
            _reachT.Clear();

            if (_nodes.ContainsKey(_startId)) ExpandForward(_startId);
            if (_nodes.ContainsKey(_targetId)) ExpandBackward(_targetId);

            UpdateConnected();
        }

        private void UpdateConnected()
        {
            if (_reachS.Count == 0 || _reachT.Count == 0)
            {
                IsConnected = false;
                return;
            }

            // 遍历较小的那个集合，最坏也只是 O(min(|S|,|T|))。
            HashSet<int> small = _reachS.Count <= _reachT.Count ? _reachS : _reachT;
            HashSet<int> large = ReferenceEquals(small, _reachS) ? _reachT : _reachS;

            foreach (int id in small)
            {
                if (large.Contains(id))
                {
                    IsConnected = true;
                    return;
                }
            }

            IsConnected = false;
        }
    }
}
