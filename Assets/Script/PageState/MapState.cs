using System.Collections.Generic;
using Script.IManager;
using Script.SelectPage;

namespace Script.PageState
{
    public class MapState : ISceneState
    {
        private readonly Dictionary<string, string> gameInfo;
        private SelectionMenu menu;

        public MapState(SceneStateController controller, Dictionary<string, string> info) : base(controller)
        {
            gameInfo = info;
            StateName = "MapState";
        }

        public override void StateBegin() => menu = SelectionMenu.Solo(m_Controller, gameInfo, Choice.Map);
        public override void StateUpdate() => menu.Tick();
    }
}
