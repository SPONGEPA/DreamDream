using System;
using System.Collections.Generic;
using Script;
using Script.Charactor;
using Script.Map;
using Script.Map.BlackAndWhite;
using Script.Map.Domino;
using UnityEngine;

namespace DreamNet
{
    public sealed class OnlineBattle
    {
        internal sealed class Member
        {
            public ICharacter Character;
            public PlayerInputHandler Handler;
            public DominoSkillController DominoSkill;
            public float Cooldown, FeedbackTime;
            public byte Feedback;
        }

        public OnlineView Session { get; }
        public bool IsHost { get; }
        public int Round { get; }
        public int LocalId { get; }
        public Arena Map { get; }
        public IReadOnlyList<Runner> Players { get; }
        public Dictionary<string, string> GameInfo { get; }
        public bool InRound => !_closed && _room.Game != null && _room.Game.Round == Round &&
            _room.Game.Map == Map && _room.Game.State != Phase.Lobby;
        public bool Playing => _ready && InRound && _room.Game.State == Phase.Playing;
        public float ReplicatedSan => _sync.Frame.San;
        internal RoundStats FinalStats => IsHost ? RoundStats.FromFrame(_sync.Frame) : _room.ReceivedStats(Round, Map);
        internal Member GetMember(int id) => _members[id - 1];

        private readonly Room _room;
        private readonly Member[] _members = new Member[Match.Capacity];
        private readonly BattleSync _sync;
        private BattleHud _hud;
        private bool _waiting, _ready, _closed, _applyingResult;
        private float _previousScale, _exitUntil, _sendElapsed;
        internal bool ConfirmingExit => Time.unscaledTime < _exitUntil;
        private int _lastFrame;

        public OnlineBattle(OnlineView session)
        {
            Session = session;
            _room = session.Room;
            IsHost = _room.IsHost;
            Round = _room.Game.Round;
            LocalId = _room.LocalId;
            Map = _room.Game.Map;
            var players = new List<Runner>(Match.Capacity);
            foreach (var seat in _room.Game.Players)
            {
                if (seat == null) continue;
                players.Add(new Runner
                {
                    Id = seat.Id, Name = seat.Name, Team = seat.Team,
                    CharacterId = seat.CharacterId, WeaponId = seat.WeaponId
                });
            }
            Players = players;
            var me = _room.Me;
            GameInfo = new Dictionary<string, string>
            {
                { "mapname", SceneRules.MapName(Map) },
                { "charactername", CharacterConfigDatabase.Get(me.CharacterId)?.characterName ?? "" },
                { "weaponname", WeaponConfigDatabase.Get(me.WeaponId)?.weaponName ?? "" },
                { "bulletname", "" }
            };
            _sync = new BattleSync(this);
        }

        internal Vector3 Spawn(int index)
        {
            SceneRules.Spawn(Map, Players, index, out float x, out float z);
            return new Vector3(x, 0, z);
        }

        internal void PauseForLoad()
        {
            _previousScale = Time.timeScale;
            _waiting = true;
            Time.timeScale = 0;
        }

        internal void SceneReady(DreamDreamGame game)
        {
            if (game == null || game.LocalCharacter == null || game.GetCharacters().Count != Players.Count)
                throw new InvalidOperationException("场景中的角色未全部创建");
            if ((Map == Arena.Domino && !(game.Rules is DominoRuleHandler)) ||
                (Map == Arena.Swarm && !(game.Rules is CockroachesSeaRuleHandler)) ||
                (Map == Arena.Tiles && !(game.Rules is BlackAndWhiteRuleHandler)))
                throw new InvalidOperationException("房间地图和战斗规则不匹配");
            if (game.Rules is DominoRuleHandler domino) domino.EnsurePlayersHooked();
            foreach (Runner seat in Players)
            {
                var actor = game.Player(seat.Id);
                if (actor == null || actor.GetRace() != (int)seat.Team || actor.GetBelong() != (int)seat.Team ||
                    actor.IsLocalPlayer != (seat.Id == LocalId) || !actor.TryGetComponent(out PlayerInputHandler handler))
                    throw new InvalidOperationException($"P{seat.Id} 的角色或阵营未正确绑定");
                _members[seat.Id - 1] = new Member
                {
                    Character = actor, Handler = handler, DominoSkill = actor.GetComponent<DominoSkillController>()
                };
            }
            _sync.Bind(game);
            _hud = new BattleHud(this);
            _ready = true;
            _room.SceneLoaded(Round);
            Debug.Log($"[DreamNet] P{LocalId} 已载入 {GameInfo["mapname"]}，共 {Players.Count} 名角色");
        }

        private void UpdateReplica(DreamDreamGame game, bool final)
        {
            if (_room.SceneFrame != null && _lastFrame != _room.FrameSequence)
            {
                _sync.Apply(game, _room.SceneFrame, _room.Game, _lastFrame == 0 || final);
                _lastFrame = _room.FrameSequence;
            }
            _sync.Interpolate();
        }

        internal bool Tick(DreamDreamGame game)
        {
            if (!_ready || _closed) return false;
            if (!IsHost && _room.ReceivedWinner(Round, Map) is Side winner)
            {
                if (InRound && _room.Game.Count() == Players.Count) UpdateReplica(game, true);
                _applyingResult = true;
                game.GameOver((int)winner);
                return true;
            }
            if (!InRound) return false;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (ConfirmingExit)
                {
                    if (IsHost) _room.CancelScene("房主已取消本局，请重新准备。");
                    else _room.Leave();
                    return false;
                }
                _exitUntil = Time.unscaledTime + 2f;
            }
            if (_room.Game.State == Phase.Countdown)
            {
                _hud.Refresh(true, ConfirmingExit);
                return true;
            }
            if (_waiting)
            {
                _waiting = false;
                Time.timeScale = _previousScale;
                GetMember(LocalId).Handler.ResetMotion();
                _sendElapsed = 1f / Match.Rate;
            }
            if (Playing)
            {
                var local = GetMember(LocalId);
                var input = local.Handler.CaptureIntent();
                if (input.MapTap && game.Rules is DominoRuleHandler && local.Character.GetRace() == 1 &&
                    Camera.main != null && !Camera.main.orthographic)
                {
                    if (input.HasAim && DominoSkillController.TryGroundAim(Camera.main, out var hit))
                    {
                        var origin = local.Character.transform.position;
                        input.WeaponYawRadians = Mathf.Atan2(input.AimX - origin.x, input.AimZ - origin.z);
                        input.AimX = hit.x;
                        input.AimY = 0f;
                        input.AimZ = hit.z;
                    }
                    else input.MapTap = false;
                }
                _room.Submit(input);
            }
            if (!InRound) return false;
            if (IsHost)
            {
                foreach (Runner player in Players)
                {
                    Member member = GetMember(player.Id);
                    member.Cooldown = Mathf.Max(0, member.Cooldown - Time.deltaTime);
                    member.FeedbackTime -= Time.deltaTime;
                    if (member.FeedbackTime <= 0) member.Feedback = 0;
                    BattleInput intent = _room.Consume(player.Id);
                    if (member.Character.IsDead) continue;
                    var weapon = intent;
                    if (intent.MapAimIsCurrent && intent.HasAim && game.Rules is DominoRuleHandler &&
                        member.Character.GetRace() == 1)
                    {
                        var origin = member.Character.transform.position;
                        var direction = intent.WeaponYawRadians is float yaw
                            ? new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw))
                            : new Vector3(intent.AimX - origin.x, 0f, intent.AimZ - origin.z);
                        var target = origin + direction.normalized * 50f;
                        weapon.AimX = target.x;
                        weapon.AimY = target.y;
                        weapon.AimZ = target.z;
                    }
                    member.Handler.SimulateIntent(weapon);
                    if (intent.MapTap) UseMapSkill(game, member, intent);
                }
            }
            else UpdateReplica(game, false);
            game.Update();
            if (!game.Initialized || _closed) return true;
            if (IsHost)
            {
                _sendElapsed += Time.unscaledDeltaTime;
                if (_sendElapsed >= 1f / Match.Rate)
                {
                    _sendElapsed %= 1f / Match.Rate;
                    _room.SetSceneFrame(Round, _sync.Capture(game));
                }
            }
            _hud.Refresh(false, ConfirmingExit);
            return true;
        }

        private static void UseMapSkill(DreamDreamGame game, Member member, BattleInput intent)
        {
            member.FeedbackTime = 1.6f;
            if (member.Cooldown > 0)
            {
                member.Feedback = 2;
                return;
            }
            bool used = false;
            float cooldown = 8f;
            if (game.Rules is BlackAndWhiteRuleHandler tiles)
                used = tiles.ClaimArea(member.Character);
            else if (game.Rules is CockroachesSeaRuleHandler swarm)
            {
                used = swarm.UseAbility(member.Character);
                cooldown = member.Character.GetRace() == 1 ? 10f : 8f;
            }
            else if (game.Rules is DominoRuleHandler domino)
            {
                used = member.DominoSkill != null && member.DominoSkill.UseOnlineSkill(intent.HasMapAim,
                    new Vector3(intent.MapAimX, intent.MapAimY, intent.MapAimZ));
                cooldown = member.Character.GetRace() == 1 ? domino.goldenCD : domino.pushCD;
            }
            if (used) member.Cooldown = cooldown;
            member.Feedback = (byte)(used ? 1 : 3);
        }

        public string SkillStatus
        {
            get
            {
                var member = GetMember(LocalId);
                if (member == null) return "";
                if (member.Character.IsDead) return "已倒地 · 2 秒后在出生点复活";
                var side = (Side)member.Character.GetRace();
                string state = member.Cooldown > 0 ? $"冷却 {member.Cooldown:F1} 秒" : "就绪";
                string help = SceneRules.How(Map, side);
                switch (member.Feedback)
                {
                    case 1: help = "已释放"; break;
                    case 2: help = "能力还在冷却"; break;
                    case 3:
                        help = Map == Arena.Swarm ? "附近 4.5 米内没有可作用的蟑螂" : Map == Arena.Tiles ? "请先站到格子上" :
                            side == Side.Angel ? "请瞄准空位，场上最多 3 张金牌" : "请靠近终点牌以外的立牌";
                        break;
                }
                return $"[Q] {SceneRules.Skill(Map, side)}    {state}\n{help}";
            }
        }

        public void TrackLine(GameObject line)
        {
            if (IsHost && Playing) _sync.TrackLine(line);
        }

        internal bool AcceptResult(DreamDreamGame game, int winner)
        {
            if (!_ready || _closed) return false;
            if (!IsHost) return _applyingResult && _room.ReceivedWinner(Round, Map) is Side result && (int)result == winner;
            if (!Playing || winner < 0 || winner > 2) return false;
            _room.SetSceneFrame(Round, _sync.Capture(game));
            _room.FinishScene(Round, (Side)winner);
            return true;
        }

        internal void Fail(Exception error, string message)
        {
            Debug.LogException(error);
            if (IsHost) _room.CancelScene(message);
            else _room.LeaveWithError(message);
        }

        internal void Close()
        {
            if (_closed) return;
            _closed = true;
            if (_waiting) Time.timeScale = _previousScale;
            _hud?.Close();
            _sync.Close();
            _hud = null;
        }
    }
}
