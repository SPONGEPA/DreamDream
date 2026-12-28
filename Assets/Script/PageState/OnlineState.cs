using DreamNet;
using Script.IManager;
using UnityEngine;

namespace Script.PageState
{
    public sealed class OnlineState : ISceneState
    {
        private OnlineView view;
        private bool enteringBattle;

        public OnlineState(SceneStateController controller, OnlineView session = null) : base(controller)
        {
            StateName = "OnlineState";
            view = session;
        }

        public override void StateBegin()
        {
            if (view == null) view = new GameObject("Dream Online").AddComponent<OnlineView>();
            view.ShowLobby();
        }

        public override void StateUpdate()
        {
            if (view == null || view.ReturnToMenu)
            {
                m_Controller.SetState(new MainMenuState(m_Controller), "MainMenuState");
                return;
            }
            if (view.Room.Game?.State != Phase.Countdown) return;
            var battle = new OnlineBattle(view);
            enteringBattle = true;
            m_Controller.SetState(new BattleState(m_Controller, battle.GameInfo, battle), "BattleState");
        }

        public override void StateEnd()
        {
            if (view == null) return;
            if (enteringBattle) view.HideLobby();
            else
            {
                view.Shutdown();
                Object.Destroy(view.gameObject);
            }
            view = null;
        }
    }
}
