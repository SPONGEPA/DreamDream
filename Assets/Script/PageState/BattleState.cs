using System.Collections.Generic;
using Script.IManager;
using Script.Map;
using UnityEngine;

namespace Script.PageState
{
    public class BattleState : ISceneState
    {
        private readonly string _mapName;
        private readonly Dictionary<string, string> selection;
        private BattleResult result;
        internal bool MissionDraw { get; set; }

        internal void CaptureResult(DreamDreamGame game)
        {
            result = new BattleResult(selection, game);
        }
        public DreamNet.OnlineBattle Online { get; }

        public BattleState(SceneStateController Controller, Dictionary<string, string> gameInfo, DreamNet.OnlineBattle online = null) : base(Controller)
        {
            Online = online;
            this.StateName = "BattleState";
            selection = new Dictionary<string, string>(gameInfo);
            selection.TryGetValue("mapname", out _mapName);
            DreamDreamGame.Instance.Initinal(gameInfo, this);
        }

        public override void StateBegin()
        {
            // 场地完全由配置生成：先按 MapConfig.arena 搭好地板/围墙/出生点/HUD/摄像机，
            // 再让 DreamDreamGame.Begin() 去 Find 这些物体。顺序反了会全部找不到。
            if (Online != null)
            {
                try
                {
                    if (!Online.InRound) return;
                    Online.PauseForLoad();
                    BuildArena();
                    var game = DreamDreamGame.Active;
                    game.Begin();
                    Online.SceneReady(game);
                }
                catch (System.Exception ex)
                {
                    Online.Fail(ex, "地图载入失败，本局已取消。");
                }
                return;
            }
            BuildArena();
            var soloGame = DreamDreamGame.Instance;
            soloGame.Begin();
            if (soloGame.Solo != null) soloGame.Rules?.SetDifficulty(soloGame.Solo.Difficulty);
        }

        /// <summary>
        /// 按地图配置生成场地。自带布景的调试场景（如白盒）可以重写成空实现，
        /// 否则 MapSceneBuilder 的清场会把它自己搭的东西一起删掉。
        /// </summary>
        protected virtual void BuildArena()
        {
            MapSceneBuilder.Build(MapConfigDatabase.Get(_mapName));
        }

        public override void StateUpdate()
        {
            var game = DreamDreamGame.Active;
            if (Online == null)
            {
                game?.Update();
                return;
            }
            try
            {
                if (game != null && Online.Tick(game)) return;
            }
            catch (System.Exception ex)
            {
                Online.Fail(ex, "场景同步中断，本局已取消。");
            }
            m_Controller.SetState(new OnlineState(m_Controller, Online.Session), "MainMenuState");
        }

        public override void StateEnd()
        {
            if (Online == null) return;
            Online.Close();
            var game = DreamDreamGame.Active;
            if (game?.Online == Online) game.CancelBattle();
        }

        public void SettingClick() { Debug.Log("setting is click"); }

        public virtual void ChangeToGameOverState(int winnerRace)
        {
            bool draw = winnerRace == 0 && (Online != null || MissionDraw);
            m_Controller.SetState(new GameOverState(m_Controller, winnerRace, Online?.Session, draw) { Result = result }, "GameOverState");
        }
    }
}
