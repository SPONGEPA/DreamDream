using System;
using System.Collections.Generic;
using Script.Charactor;
using Script.Charactor.Bullet;
using Script.Dreamer;
using Script.Map;
using Script.Map.BlackAndWhite;
using Script.Map.Domino;
using UnityEngine;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace DreamNet
{
    internal sealed class BattleSync
    {
        private sealed class Line
        {
            public int Id;
            public Transform Root;
            public PlayableDirector Director;
            public float Started;
        }

        private sealed class Shot
        {
            public int Model;
            public BulletGameObject View;
        }

        internal readonly BattleFrame Frame = new BattleFrame();
        private readonly OnlineBattle _battle;
        private readonly List<Line> _activeLines = new List<Line>();
        private readonly Dictionary<int, Line> _lineViews = new Dictionary<int, Line>();
        private readonly Dictionary<int, Transform> _bugs = new Dictionary<int, Transform>();
        private readonly Dictionary<int, Shot> _shots = new Dictionary<int, Shot>();
        private readonly Dictionary<int, Stack<Shot>> _pool = new Dictionary<int, Stack<Shot>>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private readonly List<int> _expired = new List<int>();
        private DreamerAI _dreamer;
        private GameObject _bugPrefab, _linePrefab;
        private Transform _visuals, _staging;
        private int _nextLine;
        private bool _overflow;

        internal BattleSync(OnlineBattle battle)
        {
            _battle = battle;
            Frame.Round = battle.Round;
            Frame.Map = battle.Map;
        }

        internal void Bind(DreamDreamGame game)
        {
            _dreamer = game.GetDreamer();
            if (_battle.IsHost) return;
            _visuals = new GameObject("Remote effects").transform;
            _staging = new GameObject("Inactive effects").transform;
            _staging.SetParent(_visuals, false);
            _staging.gameObject.SetActive(false);
            if (_dreamer != null)
            {
                _dreamer.enabled = false;
                DisablePhysics(_dreamer.gameObject);
                Frame.San = _dreamer.GetSan();
            }
            if (_battle.Map != Arena.Swarm) return;
            _bugPrefab = Resources.Load<GameObject>("Prefab/Map/Cockroach");
            _linePrefab = Resources.Load<GameObject>("Prefab/Dreamer/Attack/AttackLine");
            if (_bugPrefab == null || _linePrefab == null)
                throw new InvalidOperationException("蟑螂海缺少原场景表现资源");
        }

        internal static Vector3 Position(ScenePose pose) => new Vector3(pose.X, pose.Y, pose.Z);
        internal static Quaternion Rotation(ScenePose pose) => new Quaternion(pose.Qx, pose.Qy, pose.Qz, pose.Qw).normalized;

        private static ScenePose Pose(Transform root)
        {
            var p = root.position;
            var q = root.rotation;
            return new ScenePose { X = p.x, Y = p.y, Z = p.z, Qx = q.x, Qy = q.y, Qz = q.z, Qw = q.w };
        }

        private static float PlayingTime(PlayableDirector director)
        {
            return director != null && director.state == PlayState.Playing ? (float)director.time : -1f;
        }

        internal void TrackLine(GameObject root)
        {
            if (root == null) return;
            _activeLines.Add(new Line
            {
                Id = ++_nextLine, Root = root.transform, Director = root.GetComponent<PlayableDirector>(), Started = Time.time
            });
        }

        internal byte[] Capture(DreamDreamGame game)
        {
            Frame.ClearObjects();
            game.Patterns.Capture(Frame.Areas);
            Frame.HasDreamer = _dreamer != null;
            Frame.San = game.GetCurrentSan();
            if (_dreamer != null)
            {
                Frame.Dreamer = Pose(_dreamer.transform);
                Frame.StartTime = PlayingTime(_dreamer.playableDirector);
                Frame.StopTime = PlayingTime(_dreamer.playableDirectorStopAttack);
            }
            foreach (var player in _battle.Players)
            {
                var member = _battle.GetMember(player.Id);
                Frame.Actors.Add(new BattleFrame.Actor
                {
                    Id = player.Id, Pose = Pose(member.Character.transform), Hp = Mathf.Max(0, member.Character.GetHP()),
                    Walking = member.Handler.Walking, Attacking = member.Handler.Attacking,
                    Cooldown = member.Cooldown, Feedback = member.Feedback
                });
            }
            if (game.Rules is BlackAndWhiteRuleHandler tiles)
            {
                Frame.Remaining = tiles.Remaining;
                Frame.PatternTime = tiles.PatternTime;
                Frame.SkillId = tiles.SkillId;
                Frame.SkillTime = tiles.SkillTime;
                for (int i = 0; i < Frame.Owners.Length; i++) Frame.Owners[i] = (byte)tiles.OwnerAt(i);
            }
            else if (game.Rules is CockroachesSeaRuleHandler swarm)
            {
                Frame.Remaining = swarm.Remaining;
                Frame.Spawned = swarm.SpawnedTotal;
                Frame.SafeTime = swarm.SafeTime;
                foreach (var bug in swarm.Live)
                    if (bug != null && bug.isActiveAndEnabled)
                        Frame.Bugs.Add(new BattleFrame.Visual { Id = bug.SceneId, Pose = Pose(bug.transform) });
            }
            else if (game.Rules is DominoRuleHandler domino) CaptureDomino(domino);
            for (int i = _activeLines.Count - 1; i >= 0; i--)
            {
                var line = _activeLines[i];
                if (line.Root == null) { _activeLines.RemoveAt(i); continue; }
                if (Frame.Lines.Count >= BattleFrame.MaxLines) continue;
                Frame.Lines.Add(new BattleFrame.Visual
                {
                    Id = line.Id, Pose = Pose(line.Root), Time = line.Director != null ? PlayingTime(line.Director) : Time.time - line.Started
                });
            }
            Frame.ShotsClipped = false;
            foreach (var pair in game.ActiveBullets)
            {
                var bullet = pair.Key;
                if (bullet == null || !bullet.isActiveAndEnabled) continue;
                if (Frame.Bullets.Count >= BattleFrame.MaxBullets)
                {
                    if (!_overflow) Debug.LogWarning("[DreamNet] 活跃弹幕超过同步上限，本帧只同步部分表现。");
                    Frame.ShotsClipped = true;
                    _overflow = true;
                    break;
                }
                int model = bullet is DataBullet data && data.GetConfig() != null ? data.GetConfig().id : 1;
                Frame.Bullets.Add(new BattleFrame.Visual
                {
                    Id = pair.Value, Pose = Pose(bullet.transform), Model = model, Team = (byte)bullet.GetBelong()
                });
            }
            return Frame.Encode();
        }

        private void CaptureDomino(DominoRuleHandler rule)
        {
            Frame.Remaining = rule.RemainTime;
            Frame.Connected = rule.ChainConnected;
            Frame.Cascading = rule.Cascading;
            var dreamer = rule.Dreamer;
            Frame.Hand = Pose(dreamer.Hand);
            var route = dreamer.ActiveRoute;
            Frame.RouteCount = dreamer.Routes.Count;
            Frame.Route = route != null ? route.index : -1;
            Frame.Slots = route?.SlotCount ?? 0;
            Frame.Growth = route != null ? route.plan.growth : 0f;
            Frame.Filled = 0;
            if (route != null)
                foreach (var occupied in route.occupancy) if (occupied != null) Frame.Filled++;
            foreach (var piece in rule.AllPieces)
            {
                if (piece == null || piece.NodeId < 1 || !piece.gameObject.activeInHierarchy) continue;
                Frame.Pieces.Add(new BattleFrame.Piece
                {
                    Id = piece.NodeId, Pose = Pose(piece.transform), Weight = piece.Weight, Balance = piece.Balance,
                    Color = (byte)piece.PieceColor, State = (byte)piece.State, Final = piece.IsFinal,
                    Slot = piece.SlotIndex, Route = piece.RouteIndex,
                    FallX = piece.FallDirection.x, FallZ = piece.FallDirection.z
                });
            }
        }

        internal void Apply(DreamDreamGame game, byte[] data, Match match, bool snap)
        {
            Frame.Decode(data, match);
            foreach (var actor in Frame.Actors)
            {
                var member = _battle.GetMember(actor.Id);
                if (snap || member.Character.IsDead != (actor.Hp == 0)) Move(member.Character.transform, actor.Pose, 1f);
                member.Character.ApplyReplicaHealth(actor.Hp, snap);
                member.Handler.PresentMotion(actor.Walking, actor.Attacking);
                member.Feedback = actor.Feedback;
                member.Cooldown = actor.Cooldown;
            }
            if (_dreamer != null && Frame.HasDreamer)
            {
                Move(_dreamer.transform, Frame.Dreamer, 1f);
                game.SetSan_UI(Frame.San);
                DreamerScreenEffect.SetPower(_dreamer.underAttactEffect, 2f * Frame.San / Mathf.Max(1, _dreamer.sanMax));
                SyncDirector(_dreamer.playableDirector, Frame.StartTime);
                SyncDirector(_dreamer.playableDirectorStopAttack, Frame.StopTime);
            }
            if (game.Rules is BlackAndWhiteRuleHandler tiles)
            {
                foreach (var actor in Frame.Actors)
                    if (actor.Hp > 0) tiles.PressReplica(Position(actor.Pose));
                tiles.ApplyReplica(Frame.Remaining, Frame.Owners, Frame.PatternTime, Frame.SkillId, Frame.SkillTime);
            }
            else if (game.Rules is DominoRuleHandler domino) domino.ApplyReplica(Frame);
            else if (game.Rules is CockroachesSeaRuleHandler swarm)
            {
                swarm.ApplyReplica(Frame.Remaining, Frame.Bugs.Count, Frame.Spawned, Frame.SafeTime);
                ApplyBugs();
                ApplyLines();
            }
            game.Patterns.ApplyReplica(Frame.Areas);
            ApplyShots(!snap && !Frame.ShotsClipped && game.Rules is Script.Charactor.Pattern.IWarningField field
                ? field.WarningBounds : (Rect?)null);
        }

        private static void SyncDirector(PlayableDirector director, float time)
        {
            if (director == null) return;
            if (time < 0f)
            {
                if (director.state == PlayState.Playing) director.Stop();
                return;
            }
            if (director.state != PlayState.Playing) director.Play();
            if (Math.Abs(director.time - time) > 0.1)
            {
                director.time = time;
                director.Evaluate();
            }
        }

        private static void DisablePhysics(GameObject root)
        {
            foreach (var collider in root.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in root.GetComponentsInChildren<Rigidbody>(true))
            {
                body.detectCollisions = false;
                body.isKinematic = true;
            }
        }

        private void FindExpired<T>(Dictionary<int, T> objects)
        {
            _expired.Clear();
            foreach (int id in objects.Keys) if (!_seen.Contains(id)) _expired.Add(id);
        }

        private void ApplyBugs()
        {
            _seen.Clear();
            foreach (var bug in Frame.Bugs)
            {
                _seen.Add(bug.Id);
                if (_bugs.ContainsKey(bug.Id)) continue;
                var root = Object.Instantiate(_bugPrefab, Position(bug.Pose), Rotation(bug.Pose), _staging);
                foreach (var ai in root.GetComponentsInChildren<CockroachAI>(true)) ai.enabled = false;
                foreach (var logic in root.GetComponentsInChildren<Cockroach>(true)) logic.enabled = false;
                DisablePhysics(root);
                root.transform.SetParent(_visuals, true);
                _bugs.Add(bug.Id, root.transform);
            }
            FindExpired(_bugs);
            foreach (int id in _expired)
            {
                Object.Destroy(_bugs[id].gameObject);
                _bugs.Remove(id);
            }
        }

        private void ApplyLines()
        {
            _seen.Clear();
            foreach (var value in Frame.Lines)
            {
                _seen.Add(value.Id);
                if (!_lineViews.TryGetValue(value.Id, out var line))
                {
                    var root = Object.Instantiate(_linePrefab, Position(value.Pose), Rotation(value.Pose), _staging);
                    DisablePhysics(root);
                    foreach (var attack in root.GetComponentsInChildren<Script.Dreamer.DreamerAttack.NormalAttack>(true))
                        attack.enabled = false;
                    root.transform.SetParent(_visuals, true);
                    line = new Line { Id = value.Id, Root = root.transform, Director = root.GetComponent<PlayableDirector>() };
                    _lineViews.Add(value.Id, line);
                }
                Move(line.Root, value.Pose, 1f);
                SyncDirector(line.Director, value.Time);
            }
            FindExpired(_lineViews);
            foreach (int id in _expired)
            {
                Object.Destroy(_lineViews[id].Root.gameObject);
                _lineViews.Remove(id);
            }
        }

        private Shot Rent(BattleFrame.Visual value)
        {
            if (!_pool.TryGetValue(value.Model, out var stack)) _pool.Add(value.Model, stack = new Stack<Shot>());
            Shot shot;
            if (stack.Count > 0) shot = stack.Pop();
            else
            {
                var config = BulletConfigDatabase.Get(value.Model);
                if (config == null) throw new InvalidOperationException($"未找到弹幕外观配置 {value.Model}");
                var prefab = Resources.Load<BulletGameObject>(config.modelPrefabPath);
                if (prefab == null) throw new InvalidOperationException($"未找到弹幕外观 {config.modelPrefabPath}");
                var view = Object.Instantiate(prefab, _staging, false);
                view.gameObject.SetActive(false);
                DisablePhysics(view.gameObject);
                view.Setup(string.IsNullOrEmpty(config.trailPrefabPath) ? null : Resources.Load<GameObject>(config.trailPrefabPath),
                    string.IsNullOrEmpty(config.explosionPrefabPath) ? null : Resources.Load<GameObject>(config.explosionPrefabPath));
                view.transform.SetParent(_visuals, false);
                shot = new Shot { Model = value.Model, View = view };
            }
            Move(shot.View.transform, value.Pose, 1f);
            shot.View.SetBelong(value.Team);
            shot.View.gameObject.SetActive(true);
            shot.View.DistinguishBulletGameObject();
            return shot;
        }

        private void ApplyShots(Rect? shatterBounds)
        {
            _seen.Clear();
            foreach (var value in Frame.Bullets) _seen.Add(value.Id);
            FindExpired(_shots);
            foreach (int id in _expired)
            {
                Shot shot = _shots[id];
                // 快照没有销毁原因。只对正常帧中贴地、靠近边界的石膏球播放碎裂。
                if (shatterBounds.HasValue && shot.View.TryGetComponent(out PlasterRollView roll) &&
                    roll.NearEdge(shatterBounds.Value)) roll.Shatter();
                shot.View.ReturnVisual(Frame.ShotsClipped);
                _pool[shot.Model].Push(shot);
                _shots.Remove(id);
            }
            foreach (var value in Frame.Bullets)
                if (!_shots.ContainsKey(value.Id)) _shots.Add(value.Id, Rent(value));
        }

        private static void Move(Transform root, ScenePose pose, float amount)
        {
            var target = Position(pose);
            if ((target - root.position).sqrMagnitude > 9f) amount = 1f;
            root.SetPositionAndRotation(Vector3.Lerp(root.position, target, amount), Quaternion.Slerp(root.rotation, Rotation(pose), amount));
        }

        internal void Interpolate()
        {
            float amount = 1f - Mathf.Exp(-32f * Time.unscaledDeltaTime);
            foreach (var actor in Frame.Actors) Move(_battle.GetMember(actor.Id).Character.transform, actor.Pose, amount);
            foreach (var bug in Frame.Bugs) Move(_bugs[bug.Id], bug.Pose, amount);
            foreach (var shot in Frame.Bullets) Move(_shots[shot.Id].View.transform, shot.Pose, amount);
        }

        internal void Close()
        {
            if (!_battle.IsHost && _dreamer != null)
                DreamerScreenEffect.SetPower(_dreamer.underAttactEffect, 1f);
            foreach (var shot in _shots.Values)
                if (shot.View != null) shot.View.ReturnVisual(true);
            if (_visuals != null) Object.Destroy(_visuals.gameObject);
            _shots.Clear();
            _pool.Clear();
            _bugs.Clear();
            _activeLines.Clear();
            _lineViews.Clear();
        }
    }
}
