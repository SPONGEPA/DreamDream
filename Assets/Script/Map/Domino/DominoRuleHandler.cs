using System.Collections;
using System.Collections.Generic;
using Script.Charactor;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Script.Map.Domino
{
    /// <summary>
    /// 多米诺骨牌关卡规则处理器（策划案全篇的运行时落点）。
    ///
    /// 胜负：
    ///   * 最大骨牌 T 被推倒 → 梦天使胜（返回 1），倒下瞬间即判定，不等动画播完。
    ///   * 限定时间耗尽仍未倒 → 梦恶魔胜（返回 2）。平局不存在。
    ///
    /// 一帧的处理顺序：
    ///   刷新玩家数缩放 → 倒计时 → 做梦人放牌 → （若有脏标记）跑一次链条连通判定
    ///   → 技能/对手 AI → HUD。
    ///
    /// 性能约定（§6.5）：链条判定**事件驱动**，只在放牌后置脏标记，下一帧统一算一次；
    /// 删节点不会让原本不通的链变通，所以推倒/拆牌只删节点不重算连通。
    /// </summary>
    public class DominoRuleHandler : MapRuleHandler
    {
        // ── 关卡参数（策划案 §7.2 初稿值）────────────────────────────────
        public float timeLimit = 240f;
        public float placeInterval = 4f;

        /// <summary>三档难度各自的放牌间隔。难度按钮从这里取值，不再写死数字。</summary>
        public float placeIntervalEasy = 3f;
        public float placeIntervalMid = 4f;
        public float placeIntervalHard = 5f;
        public int routeCount = 3;
        public float startWeight = 1f;
        public float spacingRatio = 0.9f;
        public float growthMax = 1.4f;
        public float jitter = 0.15f;
        public int dominoMax = 120;

        /// <summary>
        /// 勾上后用本处的 startWeight / spacingRatio / growthMax / jitter
        /// 覆盖 Holder 里每条路线自己的旋钮。默认关闭，尊重策划在场景里调好的值。
        /// </summary>
        public bool overrideRouteTuning = false;

        /// <summary>
        /// 时限耗尽是否直接判梦恶魔胜。
        ///
        /// 默认 **false**：唯一的结束条件是「最终牌被推倒」。
        /// 牌铺完了、连锁演出播完了、倒计时归零了都不结束——
        /// 否则策划摆的阵一旦推不到最终牌，就会莫名其妙地读几秒秒就判负，根本看不出问题在哪。
        /// 倒计时仍然照走照显示，只是不再拿它当结束条件。
        /// </summary>
        public bool demonWinOnTimeout = false;
        public float pushRatio = DominoSpec.PushRatio;
        public float finalWeight = DominoSpec.FinalWeight;

        public float goldenCD = 25f;
        public int goldenMax = 3;
        public float pushCD = 15f;
        public float pushRange = 2f;

        /// <summary>是否生成一个恶魔方 AI 对手。关掉的话天使只需要等做梦人铺完。</summary>
        public bool enableRival = true;

        // ── 场地关键坐标 ─────────────────────────────────────────────────
        private Vector3 _startPedestal = new Vector3(0f, 0f, -16f);
        private Vector3 _finalPedestal = new Vector3(0f, 0f, 16f);
        private bool _hasPlacedStart;

        // ── 运行时 ───────────────────────────────────────────────────────
        /// <summary>当前关卡的处理器实例，供骨牌 / 技能组件回调。</summary>
        public static DominoRuleHandler Current { get; private set; }

        private DominoRuntimeHost _host;
        private DominoPool _pool;
        private DominoChainSolver _solver;
        private DominoDreamer _dreamer;
        private DominoHud _hud;
        private DominoRival _rival;
        private DominoPiece _finalPiece;

        private readonly List<DominoPiece> _standing = new List<DominoPiece>();
        private readonly List<DominoPiece> _goldenPieces = new List<DominoPiece>();
        private readonly Queue<DominoPiece> _fallen = new Queue<DominoPiece>();

        private int _nextNodeId = 1;
        private float _remainTime;
        private bool _chainDirty;
        private bool _cascading;
        private bool _finalFallen;
        private int _lastAlivePlayerCount = -1;
        private int _hookedCharacterCount = -1;

        private float _goldenTimer;
        private float _pushTimer;
        private bool _replica, _replicaConnected;
        private readonly Dictionary<int, DominoPiece> _mirrors = new Dictionary<int, DominoPiece>();
        internal IReadOnlyList<DominoPiece> AllPieces => _pool.All;
        internal string ReplicaRoute { get; private set; }
        internal bool Replica => _replica;

        // 弹幕：骨牌倒下时按颜色发射，编号对应 BulletConfigTable 里新增的四行。
        public const int BulletIdWhite = 10;
        public const int BulletIdRed = 11;
        public const int BulletIdBlue = 12;
        public const int BulletIdPurple = 13;

        public DominoChainSolver Solver => _solver;
        public DominoDreamer Dreamer => _dreamer;
        private ArenaCameraView _cameraView;
        public float RemainTime => _remainTime;
        public float TimeLimit => timeLimit;
        public int StandingCount => _standing.Count;
        public bool Cascading => _cascading;
        public bool ChainConnected => _replica ? _replicaConnected : _solver != null && _solver.IsConnected;
        public float GoldenCooldownLeft => Mathf.Max(0f, goldenCD - _goldenTimer);
        public float PushCooldownLeft => Mathf.Max(0f, pushCD - _pushTimer);
        public int GoldenAlive => _goldenPieces.Count;
        public DominoPiece FinalPiece => _finalPiece;

        /// <summary>调试 / 自动化测试用：直接改写剩余时间。</summary>
        public void SetRemainTime(float seconds)
        {
            _remainTime = Mathf.Max(0f, seconds);
        }

        // ── 生命周期 ─────────────────────────────────────────────────────

        public override void OnMapBegin()
        {
            Current = this;
            DominoRuntime.Reset();
            var online = DreamDreamGame.Active?.Online;
            _replica = online != null && !online.IsHost;
            if (online != null || DreamDreamGame.Active?.Solo != null)
            {
                enableRival = false;
                demonWinOnTimeout = true;
            }

            _remainTime = timeLimit;
            _chainDirty = false;
            _cascading = false;
            _finalFallen = false;
            _nextNodeId = 1;
            _hookedCharacterCount = -1;
            _lastAlivePlayerCount = -1;
            _goldenTimer = goldenCD; // 开局技能就绪
            _pushTimer = pushCD;
            _standing.Clear();
            _goldenPieces.Clear();
            _fallen.Clear();

            _host = DominoRuntimeHost.Create();
            _solver = new DominoChainSolver { pushRatio = pushRatio };

            GameObject poolRoot = new GameObject("Dominoes");
            _pool = new DominoPool(poolRoot.transform);

            ResolvePedestals(out DominoRouteHolder holder, out DominoRouteAsset asset);
            BuildPedestalDecor();
            if (!_replica) SpawnFinalDomino();

            List<DominoRoute> routes = ResolveRoutes(holder, asset);
            ApplyRouteTuning(routes, holder != null || asset != null);

            GameObject dreamerGo = new GameObject("DominoDreamer");
            _dreamer = dreamerGo.AddComponent<DominoDreamer>();
            _dreamer.placeInterval = placeInterval;
            var seat = Config?.arena?.dreamerSpawnPosition ?? new Vector3(0f, 0f, 28f);
            _dreamer.BuildVisual(seat, DominoRuntime.TableY);
            if (!_replica) _dreamer.Initialize(this, routes, finalWeight, pushRatio);

            _hud = _host.gameObject.AddComponent<DominoHud>();
            _hud.Bind(this);

            if (enableRival) SpawnRival();

            RefreshPlayerScale(true);
            DreamDreamGame.Instance.gameOverDelegate += OnGameOver;

            Debug.Log($"[DominoRuleHandler] 多米诺关卡开局：时限 {timeLimit}s，路线 {routes.Count} 条，最终牌重量 {finalWeight}。");
        }

        public override void OnMapUpdate()
        {
            if (_solver == null) return;

            float dt = Time.deltaTime;
            EnsurePlayersHooked();
            RefreshPlayerScale(false);

            if (!_cascading && !_finalFallen)
            {
                _remainTime = Mathf.Max(0f, _remainTime - dt);
            }

            _goldenTimer += dt;
            _pushTimer += dt;

            _dreamer?.Tick(dt, _standing.Count, dominoMax, _solver.IsConnected || _cascading);

            // 事件驱动：同一帧放了多张牌也只在这里判一次。
            if (_chainDirty)
            {
                _chainDirty = false;
                if (!_cascading && _solver.IsConnected) StartCascade();
            }

            _rival?.Tick(dt);
            SyncMissionCount(_standing.Count);
        }

        /// <summary>
        /// 胜负判定（唯一出口）。
        ///
        /// **只有最终牌 T 真的倒下才算天使胜**。T 没倒就一律返回 0 继续打：
        /// 链条连通了但演出没能把 T 推倒、做梦人把牌铺完了、连锁演出播完了，
        /// 这些都不是结束条件，玩家可以继续补牌 / 用技能再推一次。
        /// </summary>
        public override int CheckMission()
        {
            if (_finalFallen) return 1;                      // 最大骨牌倒下 → 梦天使胜
            if (_cascading) return 0;                        // 连锁演出期间不判负
            if (demonWinOnTimeout && _remainTime <= 0f) return 2; // 时限耗尽 → 梦恶魔胜（默认关闭）
            return 0;
        }

        public override void SetDifficulty(MapDifficulty difficulty)
        {
            // 三档都是可配字段：难度按钮不再往 placeInterval 上写死数字，
            // 否则 MapConfigTable 里配好的间隔一点难度就被冲掉。
            switch (difficulty)
            {
                case MapDifficulty.Hard: placeInterval = placeIntervalHard; break; // 放得越慢对天使越难
                case MapDifficulty.Mid: placeInterval = placeIntervalMid; break;
                case MapDifficulty.Easy: placeInterval = placeIntervalEasy; break;
            }

            if (_dreamer != null) _dreamer.placeInterval = placeInterval;
        }

        private readonly HashSet<int> _present = new HashSet<int>();
        private readonly List<int> _stale = new List<int>();

        internal void ApplyReplica(DreamNet.BattleFrame frame)
        {
            if (!_replica) return;
            _remainTime = frame.Remaining;
            _cascading = frame.Cascading;
            _replicaConnected = frame.Connected;
            _dreamer.ApplyHandPose(DreamNet.BattleSync.Position(frame.Hand), DreamNet.BattleSync.Rotation(frame.Hand));
            ReplicaRoute = frame.Route < 0 ? "路线：--" :
                $"路线 {frame.Route + 1}/{frame.RouteCount}：{frame.Filled}/{frame.Slots} 槽位（g={frame.Growth:F2}）";
            _present.Clear();
            _stale.Clear();
            foreach (var piece in frame.Pieces) _present.Add(piece.Id);
            foreach (int id in _mirrors.Keys) if (!_present.Contains(id)) _stale.Add(id);
            foreach (int id in _stale)
            {
                _pool.Return(_mirrors[id]);
                _mirrors.Remove(id);
            }
            _standing.Clear();
            _goldenPieces.Clear();
            _finalPiece = null;
            foreach (var state in frame.Pieces)
            {
                var position = DreamNet.BattleSync.Position(state.Pose);
                if (!_mirrors.TryGetValue(state.Id, out var piece))
                {
                    piece = _pool.Rent(position, Vector3.forward);
                    piece.Setup(this, state.Id, state.Weight, (DominoColor)state.Color);
                    _mirrors.Add(state.Id, piece);
                }
                piece.transform.SetPositionAndRotation(position, DreamNet.BattleSync.Rotation(state.Pose));
                piece.IsFinal = state.Final;
                piece.RouteIndex = state.Route;
                piece.SlotIndex = state.Slot;
                piece.ApplyReplica((DominoState)state.State, state.Balance, new Vector3(state.FallX, 0, state.FallZ));
                if (piece.IsFinal) _finalPiece = piece;
                if (piece.State != DominoState.Standing) continue;
                _standing.Add(piece);
                if (piece.IsGolden) _goldenPieces.Add(piece);
            }
            UpdateCameraBlocker();
        }

        private void UpdateCameraBlocker()
        {
            if (_cameraView != null)
                _cameraView.OrbitBlocker = _finalPiece != null ? _finalPiece.Body : null;
        }

        private void OnGameOver()
        {
            if (_cameraView != null) _cameraView.OrbitBlocker = null;
            _cameraView = null;
            _mirrors.Clear();
            if (Current == this) Current = null;
        }

        // ── 场地搭建 ─────────────────────────────────────────────────────

        /// <summary>
        /// 定位两个台座，并决定这一局的阵型从哪来。
        ///
        /// 优先级：启用的场地实例上保存的 <see cref="DominoRouteHolder"/>
        ///       → Resources 里的阵型资产
        ///       → 都没有则由 <see cref="DominoRouteFactory"/> 现场生成默认路线。
        /// </summary>
        private void ResolvePedestals(out DominoRouteHolder holder, out DominoRouteAsset asset)
        {
            holder = Object.FindObjectOfType<DominoRouteHolder>();
            var start = GameObject.Find("player1position");
            _hasPlacedStart = start != null && (holder != null || start.GetComponentInParent<DreamArenaSet>() != null);
            asset = holder != null ? holder.routeAsset : null;
            if (asset == null) asset = DominoRouteAsset.LoadDefault();

            GameObject floor = GameObject.Find("floor");
            _cameraView = holder != null ? holder.GetComponentInParent<ArenaCameraView>() : null;
            if (_cameraView == null && floor != null) _cameraView = floor.GetComponentInParent<ArenaCameraView>();
            DominoRuntime.TableY = floor != null ? floor.transform.position.y : 0f;

            if (holder != null)
            {
                _startPedestal = holder.WorldStartPedestal;
                _finalPedestal = holder.WorldFinalPedestal;
                finalWeight = holder.finalWeight;
            }
            else if (asset != null)
            {
                _startPedestal = asset.startPedestal;
                _finalPedestal = asset.finalPedestal;
                finalWeight = asset.finalWeight;
            }

            _startPedestal.y = DominoRuntime.TableY;
            _finalPedestal.y = DominoRuntime.TableY;
        }

        /// <summary>按优先级取出本局要铺的路线（世界坐标）。</summary>
        private List<DominoRoute> ResolveRoutes(DominoRouteHolder holder, DominoRouteAsset asset)
        {
            if (holder != null)
            {
                List<DominoRoute> fromHolder = holder.GetWorldRoutes();
                if (fromHolder.Count > 0)
                {
                    Debug.Log($"[DominoRuleHandler] 阵型来自场景里的 DominoRouteHolder：{fromHolder.Count} 条路线。");
                    return fromHolder;
                }
            }

            if (asset != null && asset.HasRoutes)
            {
                List<DominoRoute> fromAsset = asset.CloneRoutes();
                Debug.Log($"[DominoRuleHandler] 阵型来自资产 {asset.name}：{fromAsset.Count} 条路线。");
                return fromAsset;
            }

            Debug.LogWarning("[DominoRuleHandler] 没找到阵型资产（Resources/" +
                             $"{DominoRouteAsset.DefaultResourcePath}），本局退回代码生成的 {routeCount} 条默认路线。" +
                             "要用自己画的阵型，请在 Holder 的 Inspector 上点「保存到资产」。");
            return DominoRouteFactory.BuildDefault(_startPedestal, _finalPedestal, routeCount);
        }

        /// <summary>
        /// 把关卡参数刷到每条路线上。
        ///
        /// <paramref name="authored"/> 为 true（路线来自场景里的 Holder）时默认**不覆盖**：
        /// 策划在 Holder 上一条条调好的 spacingRatio / growthMax 必须生效，
        /// 否则 Inspector 显示「可行 N 张牌」而运行时用的是另一套参数，两边永远对不上。
        /// 想统一用关卡参数压一遍，勾 <see cref="overrideRouteTuning"/>。
        /// </summary>
        private void ApplyRouteTuning(List<DominoRoute> routes, bool authored)
        {
            foreach (DominoRoute route in routes)
            {
                if (authored && !overrideRouteTuning)
                {
                    // 唯一的强制保底：单步增长不能超过推倒倍率，否则一定断链。
                    route.growthMax = Mathf.Min(route.growthMax, pushRatio);
                    continue;
                }

                route.startWeight = startWeight;
                route.spacingRatio = spacingRatio;
                route.growthMax = Mathf.Min(growthMax, pushRatio);
                route.jitter = jitter;
            }
        }

        /// <summary>两个台座画成扁圆柱，方便玩家一眼看出链条的头和尾。</summary>
        private void BuildPedestalDecor()
        {
            CreatePedestal("StartPedestal", _startPedestal, 1.2f, new Color(0.95f, 0.85f, 0.35f));
            CreatePedestal("FinalPedestal", _finalPedestal, 3.4f, new Color(0.9f, 0.35f, 0.3f));
        }

        private static void CreatePedestal(string pedestalName, Vector3 position, float radius, Color color)
        {
            GameObject go = WhiteBoxPrimitive.Create(PrimitiveType.Cylinder, color);
            go.name = pedestalName;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.position = position + Vector3.up * 0.02f;
            go.transform.localScale = new Vector3(radius, 0.02f, radius);
        }

        private void SpawnFinalDomino()
        {
            // 开局场景里唯一预先存在的骨牌就是最终牌 T（§5.0）。
            Vector3 forward = (_startPedestal - _finalPedestal).normalized;
            _finalPiece = _pool.Rent(_finalPedestal, forward);
            _finalPiece.Setup(this, _nextNodeId++, finalWeight, DominoColor.White);
            _finalPiece.IsFinal = true;
            UpdateCameraBlocker();
            _standing.Add(_finalPiece);

            _solver.AddNode(_finalPiece.NodeId, _finalPedestal, forward, _finalPiece.Weight,
                _finalPiece.Height, _finalPiece.Width, false, false, _finalPiece);
            _solver.SetTarget(_finalPiece.NodeId);
        }

        /// <summary>
        /// 给角色挂上关卡专属组件（技能 + 与骨牌的物理交互）。
        ///
        /// 注意时序：<c>DreamDreamGame.Begin()</c> 是先 <c>MapBegin</c> 再 <c>InitCharacter</c>，
        /// 所以 <see cref="OnMapBegin"/> 里角色还不存在。这里改成每帧兜一次，
        /// 角色出现（或中途新增）时立刻补挂。只有旧白盒需要额外推算起点。
        /// </summary>
        internal void EnsurePlayersHooked()
        {
            List<ICharacter> characters = DreamDreamGame.Instance.GetCharacters();
            if (characters == null || characters.Count == _hookedCharacterCount) return;

            _hookedCharacterCount = characters.Count;

            foreach (ICharacter character in characters)
            {
                if (character == null) continue;
                if (character.GetComponent<DominoSkillController>() != null) continue;

                DominoSkillController skill = character.gameObject.AddComponent<DominoSkillController>();
                skill.Bind(this, character);

                if (_replica) continue;
                DominoPlayerBody body = character.gameObject.AddComponent<DominoPlayerBody>();
                body.Bind(this);

                if (!_hasPlacedStart && DreamDreamGame.Active?.Online == null && DreamDreamGame.Active?.Solo == null)
                    character.transform.position = ResolvePlayerSpawn();
            }

            RefreshPlayerScale(true);
        }

        /// <summary>出生点挪到起始台座斜前方，既能第一时间护住起始牌，又不会压在槽位上。</summary>
        private Vector3 ResolvePlayerSpawn()
        {
            Vector3 dir = _finalPedestal - _startPedestal;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir);

            Vector3 spawn = _startPedestal - side * 7f + dir * 2f;
            spawn.y = DominoRuntime.TableY;
            return spawn;
        }

        private void SpawnRival()
        {
            GameObject go = new GameObject("DominoRival");
            _rival = go.AddComponent<DominoRival>();
            Vector3 spawn = Vector3.Lerp(_startPedestal, _finalPedestal, 0.75f) + new Vector3(6f, 0f, 0f);
            spawn.y = DominoRuntime.TableY;
            _rival.Bind(this, spawn);
        }

        // ── 放牌 ─────────────────────────────────────────────────────────

        /// <summary>做梦人在指定路线的指定槽位放一张牌。</summary>
        public DominoPiece SpawnRouteDomino(DominoRouteRuntime route, int slotIndex)
        {
            if (route == null || !route.Feasible) return null;
            if (slotIndex < 0 || slotIndex >= route.SlotCount) return null;
            if (route.occupancy[slotIndex] != null) return null;

            DominoSlot slot = route.plan.slots[slotIndex];
            Vector3 pos = new Vector3(slot.position.x, DominoRuntime.TableY, slot.position.z);

            DominoColor color = PickColor(slotIndex, route.SlotCount);
            DominoPiece piece = CreateDomino(pos, slot.forward, slot.weight, color);
            piece.RouteIndex = route.index;
            piece.SlotIndex = slotIndex;
            route.occupancy[slotIndex] = piece;

            // 起始台座上的那张就是链条起点 S。它被拆掉再补上时也要重新指认。
            if (slotIndex == 0) _solver.SetStart(piece.NodeId);
            return piece;
        }

        /// <summary>天使技能「黄金骨牌」：在指定位置生成一张固定 Medium 档的金色牌。</summary>
        public DominoPiece SpawnGoldenDomino(Vector3 position, Vector3 forward)
        {
            position.y = DominoRuntime.TableY;
            DominoPiece piece = CreateDomino(position, forward, DominoSpec.GoldenWeight, DominoColor.Gold);
            _goldenPieces.Add(piece);
            return piece;
        }

        private DominoPiece CreateDomino(Vector3 position, Vector3 forward, float weight, DominoColor color)
        {
            DominoPiece piece = _pool.Rent(position, forward);
            piece.Setup(this, _nextNodeId++, weight, color);
            _standing.Add(piece);

            _solver.AddNode(piece.NodeId, position, forward, piece.Weight, piece.Height, piece.Width,
                piece.IsGolden, piece.IsPurple, piece);

            // §6.4：只有「加牌」才需要重算连通，这里置脏标记，下一帧统一处理一次。
            _chainDirty = true;
            return piece;
        }

        /// <summary>
        /// 颜色分布：整体以白为主，链条中后段多给一些「有戏」的颜色，
        /// 让越靠近最终牌的位置越值得抢。
        /// </summary>
        private static DominoColor PickColor(int slotIndex, int slotCount)
        {
            float t = slotCount <= 1 ? 1f : slotIndex / (float)(slotCount - 1);
            float roll = Random.value;

            if (roll < 0.55f - t * 0.2f) return DominoColor.White;
            if (roll < 0.70f) return DominoColor.Red;
            if (roll < 0.82f) return DominoColor.Blue;
            if (roll < 0.92f) return DominoColor.Green;
            return DominoColor.Purple;
        }

        /// <summary>
        /// 指定位置能不能放牌：不能落在已有牌的碰撞体内（§3.1 黄金骨牌约束）。
        /// </summary>
        public bool IsPlacementFree(Vector3 position, float weight)
        {
            float radius = Mathf.Max(DominoSpec.Width(weight), DominoSpec.Thickness(weight)) * 0.6f;
            foreach (DominoPiece piece in _standing)
            {
                if (piece == null || piece.State != DominoState.Standing) continue;

                Vector3 d = piece.transform.position - position;
                d.y = 0f;
                float minDist = radius + Mathf.Max(piece.Width, piece.Thickness) * 0.6f;
                if (d.sqrMagnitude < minDist * minDist) return false;
            }

            return true;
        }

        // ── 骨牌事件回调 ─────────────────────────────────────────────────

        /// <summary>骨牌被打中时的反馈钩子（命中强度已按角度折算）。</summary>
        public void OnDominoHit(DominoPiece piece, float angleFactor)
        {
            // 表现留给 DominoPiece 自己做（摇摆 + 发光），这里只作为扩展点。
        }

        /// <summary>
        /// 骨牌倒下的完整结算（策划案 §4.4）：
        /// 出图 → 范围伤害 → 冲击波 → 弹幕 → 链式推倒 → 标记已倒下。
        /// </summary>
        public void OnDominoToppled(DominoPiece piece, Vector3 direction, DominoFallCause cause)
        {
            if (piece == null) return;

            _standing.Remove(piece);
            _goldenPieces.Remove(piece);
            _solver.RemoveNode(piece.NodeId);

            if (piece.RouteIndex >= 0 && _dreamer != null)
            {
                foreach (DominoRouteRuntime route in _dreamer.Routes)
                {
                    if (route.index != piece.RouteIndex) continue;
                    _dreamer.NotifySlotCleared(route, piece.SlotIndex);
                    break;
                }
            }

            float areaScale = piece.PieceColor == DominoColor.Red ? 1.3f : 1f;
            ApplyFallAreaDamage(piece, areaScale);
            ApplyShockwave(piece);
            SpawnFallBullets(piece);
            ApplyColorEffects(piece);
            PropagateChain(piece, areaScale);

            if (piece.IsFinal)
            {
                _finalFallen = true;
                Debug.Log("[DominoRuleHandler] 最终牌倒下 —— 梦天使胜利！");
            }

            RecycleOldFallen(piece);
        }

        /// <summary>
        /// 已倒下的牌保留下来当掩体，但不能无限堆积。
        /// 超过上限就把最老的一张回收进对象池复用（§6.5.6 / §6.5.7），
        /// 全程不 Destroy，避免后期 GC 峰值。
        /// </summary>
        private void RecycleOldFallen(DominoPiece piece)
        {
            _fallen.Enqueue(piece);

            int keep = Mathf.Max(20, dominoMax / 2);
            while (_fallen.Count > keep)
            {
                DominoPiece old = _fallen.Dequeue();
                if (old != null && old != _finalPiece) _pool.Return(old);
            }
        }

        /// <summary>倒下覆盖区域内的梦精灵吃 k_dmg * weight 伤害，红色 ×2。</summary>
        private void ApplyFallAreaDamage(DominoPiece piece, float areaScale)
        {
            int damage = DominoSpec.FallDamage(piece.Weight);
            if (piece.PieceColor == DominoColor.Red) damage *= 2;

            Collider[] hits = Physics.OverlapBox(
                piece.GetFallAreaCenter(areaScale),
                piece.GetFallAreaHalfExtents(areaScale),
                piece.GetFallAreaRotation());

            HashSet<HPElement> damaged = new HashSet<HPElement>();
            foreach (Collider hit in hits)
            {
                if (hit == null) continue;

                HPElement victim = hit.GetComponentInParent<HPElement>();
                if (victim == null || victim is DominoPiece) continue;
                if (victim is IBullet) continue;
                if (!damaged.Add(victim)) continue;

                DreamDreamGame.Instance.Damage(victim, piece, damage);
            }
        }

        /// <summary>
        /// 冲击波：对邻近**比自己轻**的牌施加 ΔB，方向是「冲击波传来方向的反面」。
        /// 紫色（回响）强度 ×2，可越级推动比自己重一档的牌。
        /// </summary>
        private void ApplyShockwave(DominoPiece piece)
        {
            float strength = piece.Weight * DominoSpec.KHp * 0.35f;
            float radius = piece.Height * 1.1f;
            bool purple = piece.IsPurple;
            if (purple) strength *= 2f;

            foreach (DominoPiece other in _standing)
            {
                if (other == null || other == piece || other.State != DominoState.Standing) continue;

                Vector3 d = other.transform.position - piece.transform.position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > radius || dist < 0.0001f) continue;

                float weightLimit = purple ? piece.Weight * 2f : piece.Weight;
                if (other.Weight > weightLimit) continue;

                float falloff = 1f - dist / radius;
                other.ApplyImpulse(d / dist, strength * falloff);
            }
        }

        /// <summary>按颜色发射对应形态的弹幕（§4.5）。</summary>
        private void SpawnFallBullets(DominoPiece piece)
        {
            Vector3 origin = piece.transform.position + Vector3.up * Mathf.Max(0.4f, piece.Height * 0.25f);

            switch (piece.PieceColor)
            {
                case DominoColor.White:
                    EmitRing(origin, BulletIdWhite, 8, 0f);
                    break;
                case DominoColor.Red:
                    EmitRing(origin, BulletIdRed, 16, 0f);
                    break;
                case DominoColor.Blue:
                    EmitRing(origin, BulletIdBlue, 6, 15f);
                    break;
                case DominoColor.Purple:
                    EmitRing(origin, BulletIdPurple, 10, 0f);
                    EmitRing(origin, BulletIdPurple, 10, 18f);
                    break;
                // 绿（滋养）与金（天使技能）不发弹幕。
            }
        }

        private static void EmitRing(Vector3 origin, int bulletId, int count, float angleOffset)
        {
            if (!DreamDreamGame.Instance.Initialized) return;

            for (int i = 0; i < count; i++)
            {
                float angle = 360f / count * i + angleOffset;
                Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                IBullet bullet = DreamDreamGame.Instance.CreateBullet(bulletId, origin, rot, 0);
                if (bullet == null) return; // 配置缺失时不必刷屏报错

                Rigidbody rb = bullet.GetComponent<Rigidbody>();
                if (rb != null) rb.velocity = bullet.transform.forward * bullet.GetSpeed();
            }
        }

        /// <summary>绿（滋养）与蓝（凝滞）的附加效果。</summary>
        private void ApplyColorEffects(DominoPiece piece)
        {
            if (piece.PieceColor == DominoColor.Green)
            {
                float radius = piece.Height * 2.2f;
                foreach (DominoPiece other in _standing)
                {
                    if (other == null || other.State != DominoState.Standing) continue;
                    if ((other.transform.position - piece.transform.position).sqrMagnitude > radius * radius) continue;
                    other.HealBalance();
                }
            }
            else if (piece.PieceColor == DominoColor.Blue)
            {
                Collider[] hits = Physics.OverlapSphere(piece.transform.position, piece.Height * 1.5f);
                foreach (Collider hit in hits)
                {
                    DominoPlayerBody body = hit.GetComponentInParent<DominoPlayerBody>();
                    if (body != null) body.ApplySlow(0.5f, DominoPiece.SlowDuration);
                }
            }
        }

        /// <summary>
        /// 链式推倒：倒下覆盖区里的下一张牌被压倒。
        /// 金色牌倒下时无条件推倒下一张（§4.5）。
        /// </summary>
        private void PropagateChain(DominoPiece piece, float areaScale)
        {
            Vector3 center = piece.GetFallAreaCenter(areaScale);
            Vector3 half = piece.GetFallAreaHalfExtents(areaScale);
            Quaternion rot = piece.GetFallAreaRotation();

            List<DominoPiece> victims = new List<DominoPiece>();
            foreach (DominoPiece other in _standing)
            {
                if (other == null || other == piece || other.State != DominoState.Standing) continue;

                Vector3 local = Quaternion.Inverse(rot) * (other.transform.position - center);
                if (Mathf.Abs(local.x) > half.x + other.Width * 0.5f) continue;
                if (Mathf.Abs(local.z) > half.z + other.Width * 0.5f) continue;

                bool ok = piece.PieceColor == DominoColor.Gold ||
                          DominoSpec.CanPushByWeight(piece.Weight, other.Weight, other.IsGolden, piece.IsPurple);
                if (ok) victims.Add(other);
            }

            if (victims.Count == 0) return;
            if (_host == null)
            {
                foreach (DominoPiece victim in victims) victim.Topple(piece.FallDirection, DominoFallCause.Chain);
                return;
            }

            _host.StartCoroutine(DelayedTopple(victims, piece.FallDirection, 0.12f));
        }

        private static IEnumerator DelayedTopple(List<DominoPiece> victims, Vector3 direction, float delay)
        {
            yield return new WaitForSeconds(delay);
            foreach (DominoPiece victim in victims)
            {
                if (victim != null) victim.Topple(direction, DominoFallCause.Chain);
            }
        }

        // ── 连锁演出 ─────────────────────────────────────────────────────

        /// <summary>
        /// 链条连通时从 S 开始播放整条链的连锁倒下。
        /// 演出期间不可打断（§6.4 决议 4），但**演出结束若 T 还站着就解锁**，
        /// 让玩家继续补牌再推一次——只有 T 倒下才算结束。
        /// </summary>
        private void StartCascade()
        {
            List<int> path = _solver.FindPath();
            if (path == null || path.Count == 0)
            {
                Debug.LogWarning("[DominoRuleHandler] 判定为连通但找不到路径，忽略本次。");
                return;
            }

            // 路径必须真的通到最终牌。不含 T 的路径推完也白推，
            // 放进来只会把关卡锁在「演出中」这个不可逆状态里。
            if (_finalPiece != null && !path.Contains(_finalPiece.NodeId))
            {
                Debug.LogWarning("[DominoRuleHandler] 连通路径不含最终牌，跳过本次演出。");
                return;
            }

            _cascading = true;

            List<DominoPiece> pieces = new List<DominoPiece>(path.Count);
            foreach (int id in path)
            {
                DominoChainSolver.Node node = _solver.GetNode(id);
                if (node?.owner is DominoPiece piece) pieces.Add(piece);
            }

            Debug.Log($"[DominoRuleHandler] 链条连通！共 {pieces.Count} 张牌，开始连锁演出。");
            if (_host != null) _host.StartCoroutine(CascadeRoutine(pieces));
        }

        private IEnumerator CascadeRoutine(List<DominoPiece> pieces)
        {
            // 路径高亮预演 0.5 秒（§9）。
            yield return new WaitForSeconds(0.5f);

            float interval = 0.32f;
            for (int i = 0; i < pieces.Count; i++)
            {
                DominoPiece piece = pieces[i];
                if (piece == null) continue;

                Vector3 dir = i + 1 < pieces.Count && pieces[i + 1] != null
                    ? pieces[i + 1].transform.position - piece.transform.position
                    : piece.FallDirection;

                if (piece.State == DominoState.Standing)
                {
                    piece.Topple(dir, DominoFallCause.Cascade);
                }

                yield return new WaitForSeconds(interval);
                // 越倒越急促（§11.2：给长链加速度曲线，避免演出拖太久）。
                interval = Mathf.Max(0.05f, interval * 0.9f);
            }

            // 演出结束，T 还站着 → 这一波没成。解锁回可操作状态，别把关卡卡死。
            if (!_finalFallen)
            {
                _cascading = false;
                Debug.LogWarning("[DominoRuleHandler] 连锁演出播完但最终牌没倒，链条解锁，可以继续补牌再推。" +
                                 "多半是最后一段推不动，看下面的断点诊断。");
                DiagnoseChainBreak();
            }
        }

        /// <summary>
        /// 链条为什么推不到最终牌：找出「从 S 出发能推到的最后一张牌」，
        /// 报出它到最终牌的距离与重量条件，直接告诉策划该改哪里。
        /// </summary>
        private void DiagnoseChainBreak()
        {
            if (_finalPiece == null) return;

            DominoPiece nearest = null;
            float best = float.MaxValue;
            foreach (DominoPiece piece in _standing)
            {
                if (piece == null || piece.IsFinal) continue;

                float dist = Vector3.Distance(piece.transform.position, _finalPiece.transform.position);
                if (dist >= best) continue;
                best = dist;
                nearest = piece;
            }

            if (nearest == null)
            {
                Debug.LogWarning("[DominoRuleHandler] 断点诊断：最终牌旁边一张站着的牌都没有，链条根本没铺到终点。");
                return;
            }

            bool weightOk = DominoSpec.CanPushByWeight(nearest.Weight, _finalPiece.Weight, false, nearest.IsPurple);
            float need = _finalPiece.Weight / pushRatio;
            float reach = nearest.Height + _finalPiece.Width * 0.5f;

            DominoChainSolver.Node fromNode = _solver.GetNode(nearest.NodeId);
            DominoChainSolver.Node toNode = _solver.GetNode(_finalPiece.NodeId);
            bool edgeExists = fromNode != null && toNode != null && _solver.CanPush(fromNode, toNode);

            Debug.LogWarning(
                $"[DominoRuleHandler] 断点诊断：离最终牌最近的站立牌 w={nearest.Weight:F1}、h={nearest.Height:F2}，" +
                $"距离 {best:F2}（够到距离 {reach:F2}）。" +
                $"重量条件{(weightOk ? "满足" : $"不满足，至少要 w={need:F1}")}，" +
                $"距离条件{(best <= reach ? "满足" : "不满足")}。" +
                (edgeExists
                    ? "图上这条边是通的，说明是物理演出没推动。"
                    : "图上这条边不存在——请在阵型编辑器里把路线末端画成正对最终牌台座。"));
        }

        // ── 地图技能 ─────────────────────────────────────────────────────

        /// <summary>天使技能：在指定位置放一张黄金骨牌。成功返回 true。</summary>
        public bool TryUseGolden(Vector3 position, Vector3 forward)
        {
            if (_goldenTimer < goldenCD || !PlaceGolden(position, forward)) return false;
            _goldenTimer = 0f;
            return true;
        }

        internal bool PlaceGolden(Vector3 position, Vector3 forward)
        {
            if (_replica || _cascading || _goldenPieces.Count >= goldenMax) return false;
            float edge = (Config?.arena?.fieldSize ?? 46f) * 0.5f - 0.5f;
            if (Mathf.Abs(position.x) > edge || Mathf.Abs(position.z) > edge) return false;
            if (!IsPlacementFree(position, DominoSpec.GoldenWeight)) return false;
            SpawnGoldenDomino(position, forward);
            return true;
        }

        /// <summary>恶魔技能：直接推倒范围内最近的一张牌（最终牌免疫）。</summary>
        public bool TryUseBrutePush(Vector3 origin)
        {
            if (_pushTimer < pushCD || !PushStanding(origin)) return false;
            _pushTimer = 0f;
            return true;
        }

        internal bool PushStanding(Vector3 origin)
        {
            if (_replica || _cascading) return false;
            DominoPiece target = FindNearestStanding(origin, pushRange, excludeFinal: true);
            if (target == null) return false;
            Vector3 dir = target.transform.position - origin;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = target.transform.forward;
            target.ForceTopple(dir.normalized, DominoFallCause.DemonPush);
            return true;
        }

        /// <summary>找范围内最近的一张直立骨牌。</summary>
        public DominoPiece FindNearestStanding(Vector3 origin, float range, bool excludeFinal)
        {
            DominoPiece best = null;
            float bestSqr = range * range;

            foreach (DominoPiece piece in _standing)
            {
                if (piece == null || piece.State != DominoState.Standing) continue;
                if (excludeFinal && piece.IsFinal) continue;

                Vector3 d = piece.transform.position - origin;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = piece;
                }
            }

            return best;
        }

        /// <summary>供对手 AI 挑目标：优先挑靠后的大牌（拆后段收益最高，§5.3 注）。</summary>
        public DominoPiece PickSabotageTarget()
        {
            DominoPiece best = null;
            float bestScore = float.MinValue;

            foreach (DominoPiece piece in _standing)
            {
                if (piece == null || piece.State != DominoState.Standing) continue;
                if (piece.IsFinal) continue;

                float score = piece.SlotIndex >= 0 ? piece.SlotIndex * 2f + piece.Weight : piece.Weight;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = piece;
                }
            }

            return best;
        }

        public IReadOnlyList<DominoPiece> StandingPieces => _standing;

        // ── 玩家数缩放 ───────────────────────────────────────────────────

        /// <summary>
        /// 存活梦精灵数变化时才重算一次缩放系数并缓存，
        /// 绝不每帧对每张牌求值（§4.6）。
        /// </summary>
        private void RefreshPlayerScale(bool force)
        {
            int count = 0;
            List<ICharacter> characters = DreamDreamGame.Instance.GetCharacters();
            if (characters != null)
            {
                foreach (ICharacter c in characters)
                {
                    if (c != null && !c.IsDead) count++;
                }
            }

            if (_rival != null && _rival.IsAlive) count++;

            if (!force && count == _lastAlivePlayerCount) return;

            _lastAlivePlayerCount = count;
            DominoRuntime.RecomputePlayerScale(count);
        }

#if UNITY_EDITOR
        /// <summary>编辑器下画出链条图：绿 = 有效边，高亮 = 在可达集里的牌。</summary>
        public void DebugDrawGraph()
        {
            if (_solver == null) return;

            foreach (DominoChainSolver.Node node in _solver.Nodes)
            {
                Vector3 from = node.position + Vector3.up * 0.15f;

                bool inS = _solver.IsInReachS(node.id);
                bool inT = _solver.IsInReachT(node.id);
                if (inS || inT)
                {
                    Color c = inS && inT ? Color.magenta : (inS ? Color.cyan : Color.yellow);
                    Debug.DrawRay(from, Vector3.up * node.height, c);
                }

                foreach (int to in node.outEdges)
                {
                    DominoChainSolver.Node other = _solver.GetNode(to);
                    if (other == null) continue;
                    Debug.DrawLine(from, other.position + Vector3.up * 0.15f, Color.green);
                }
            }
        }
#endif
    }
}
