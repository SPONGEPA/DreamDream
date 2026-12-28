using System.Collections.Generic;
using Script.IManager;
using Script.SelectPage;

namespace Script.PageState
{
    public class CharactorState : ISceneState
    {
        private readonly Dictionary<string, string> gameInfo;
        private SelectionMenu menu;

        public CharactorState(SceneStateController controller, Dictionary<string, string> info) : base(controller)
        {
            gameInfo = info;
            StateName = "CharactorState";
        }

        public override void StateBegin() => menu = SelectionMenu.Solo(m_Controller, gameInfo, Choice.Character);
        public override void StateUpdate() => menu.Tick();
    }
}
