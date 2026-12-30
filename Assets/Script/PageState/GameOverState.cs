using System.Collections.Generic;
using DreamNet;
using Script.Charactor;
using Script.IManager;
using Script.Map;
using Script.Map.BlackAndWhite;
using Script.Map.Domino;
using Script.SelectPage;
using UnityEngine;

namespace Script.PageState
{
    internal sealed class BattleResult
    {
        private readonly Dictionary<string, string> selection;
        internal readonly string MapKey, Loadout, Mode;
        internal readonly RoundStats Stats;
        internal readonly Side Team;
        internal readonly List<KeyValuePair<string, string>> RaceStats;

        internal BattleResult(Dictionary<string, string> info, DreamDreamGame game)
        {
            selection = info;
            info.TryGetValue("mapname", out MapKey);
            info.TryGetValue("charactername", out string character);
            info.TryGetValue("weaponname", out string weapon);
            var role = string.IsNullOrEmpty(character) ? null : CharacterConfigDatabase.Get(character);
            var equipment = string.IsNullOrEmpty(weapon) ? null : WeaponConfigDatabase.Get(weapon);
            if (game.LocalCharacter != null)
            {
                Team = (Side)game.LocalCharacter.GetRace();
                if (game.LocalCharacter.GetWeapon() is DataWeapon selected) equipment = selected.GetConfig();
            }
            var items = new List<string>();
            if (Team != Side.None) items.Add(Labels.Team(Team));
            if (role != null) items.Add(MenuOption.CharacterTitle(role));
            if (equipment != null) items.Add(MenuOption.WeaponTitle(equipment));
            Loadout = string.Join("    /    ", items);
            var online = game.Online;
            if (online != null)
            {
                Mode = $"第 {online.Round} 局    ·    {online.Players.Count} 人联机    /    P{online.LocalId}";
                Stats = online.FinalStats;
                return;
            }
            Mode = game.Solo == null ? "单人模式" : "单人对战    /    对手：" + Labels.Team((Side)(3 - (int)Team)) + " AI";
            if (game.Rules is Script.Map.Climbing.ClimbingRuleHandler climb && climb.Racing)
                RaceStats = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("星台  ·  梦天使", $"{climb.Reached(1)} / {climb.Total}"),
                    new KeyValuePair<string, string>("星台  ·  梦恶魔", $"{climb.Reached(2)} / {climb.Total}")
                };
            else if (game.Rules is BlackAndWhiteRuleHandler tiles)
                Stats = RoundStats.Tiles(tiles.White, tiles.Black);
            else if (game.Rules is CockroachesSeaRuleHandler swarm)
                Stats = RoundStats.Swarm(swarm.CurrentNum, swarm.SafeTime);
            else if (game.Rules is DominoRuleHandler domino)
            {
                var route = domino.Dreamer != null ? domino.Dreamer.ActiveRoute : null;
                int filled = 0;
                if (route?.occupancy != null)
                    foreach (var piece in route.occupancy) if (piece != null) filled++;
                byte? end = domino.FinalPiece == null ? (byte?)null : (byte)domino.FinalPiece.State;
                Stats = RoundStats.Domino(filled, route?.SlotCount ?? 0, domino.ChainConnected, end, domino.Cascading);
            }
        }

        internal Dictionary<string, string> Replay() => new Dictionary<string, string>(selection);
    }

    public class GameOverState : ISceneState
    {
        private readonly int _winnerRace;
        private readonly OnlineView _session;
        private readonly bool _draw;
        private float _autoReturnAt;
        private bool _returning;
        private MenuPage page;
        internal BattleResult Result { get; set; }

        public GameOverState(SceneStateController Controller, int winnerRace, OnlineView session = null, bool draw = false) : base(Controller)
        {
            StateName = "GameOverState";
            _winnerRace = winnerRace;
            _session = session;
            _draw = draw;
        }

        public override void StateBegin()
        {
            bool online = _session != null;
            bool guest = online && _session.Room?.IsHost == false;
            if (guest) _autoReturnAt = Time.unscaledTime + 2f;
            page = MenuPage.Scene();
            var view = page.GetComponent<ResultView>();
            var accent = _draw ? MenuPage.Gold : _winnerRace == 1 ? MenuPage.Blue : _winnerRace == 2 ? MenuPage.Pink : MenuPage.Soft;
            string title = _draw ? "平局！" : _winnerRace == 1 ? "梦天使胜利！" : _winnerRace == 2 ? "梦恶魔胜利！" : "GAME OVER";
            string caption = Result?.Mode ?? "";
            if (!_draw && (_winnerRace == 1 || _winnerRace == 2) && Result != null && Result.Team != Side.None)
                caption += (int)Result.Team == _winnerRace ? "    ·    我方胜利" : "    ·    我方落败";
            view.Mode.text = caption;
            view.Title.text = title;
            view.Title.color = accent;
            view.Map.text = MenuOption.MapTitle(Result?.MapKey);
            view.Loadout.text = Result?.Loadout ?? "";
            view.ShowStats(Result?.RaceStats ?? StatValues(Result?.MapKey, Result?.Stats));
            view.Present(_draw, _winnerRace, (int)(Result?.Team ?? Side.None));

            bool replay = !online && Result != null;
            page.Bind(view.ShowActions(online, guest, replay), OnReturnMainMenuBtnClick);
            if (replay) page.Bind(view.Replay, Replay);
        }

        internal static List<KeyValuePair<string, string>> StatValues(string mapKey, RoundStats stats)
        {
            var values = new List<KeyValuePair<string, string>>(3);
            if (stats == null) return values;
            void Add(string title, string value) => values.Add(new KeyValuePair<string, string>(title, value));
            switch (mapKey)
            {
                case "BlackAndWhite":
                    Add("白格  ·  梦天使", stats.White.ToString());
                    Add("黑格  ·  梦恶魔", stats.Black.ToString());
                    Add("格数差", Mathf.Abs(stats.White - stats.Black).ToString());
                    break;
                case "CockroachesSea":
                    Add("剩余蟑螂", stats.Bugs + " 只");
                    Add("连续清场", $"{stats.SafeTime:0.0} 秒");
                    break;
                case "Domino":
                    if (stats.Slots > 0) Add("剩余立牌 / 总槽位", stats.Filled + " / " + stats.Slots);
                    Add("牌路状态", stats.Cascading ? "已触发连锁" : stats.Connected ? "已连通" : "未连通");
                    if (stats.FinalState.HasValue)
                    {
                        var state = (DominoState)stats.FinalState.Value;
                        Add("终点牌", state == DominoState.Standing ? "直立" : state == DominoState.Falling ? "已开始倒下" : "已倒下");
                    }
                    break;
            }
            return values;
        }

        public override void StateUpdate()
        {
            if (_returning) return;
            if (_session == null)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) OnReturnMainMenuBtnClick();
                return;
            }
            var phase = _session.Room?.Game?.State;
            bool waiting = phase == Phase.Result || (phase == Phase.Lobby && Time.unscaledTime < _autoReturnAt);
            if (!waiting || Input.GetKeyDown(KeyCode.Escape)) OnReturnMainMenuBtnClick();
        }

        private void Replay()
        {
            if (_returning || _session != null || Result == null) return;
            _returning = true;
            page.Seal();
            m_Controller.SetState(new BattleState(m_Controller, Result.Replay()), "BattleState");
        }

        private void OnReturnMainMenuBtnClick()
        {
            if (_returning) return;
            _returning = true;
            page.Seal();
            if (_session == null)
            {
                m_Controller.SetState(new MainMenuState(m_Controller), "MainMenuState");
                return;
            }
            if (_session.Room?.IsHost == true) _session.Room.Rematch();
            m_Controller.SetState(new OnlineState(m_Controller, _session), "MainMenuState");
        }
    }
}
