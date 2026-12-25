using System.Collections.Generic;
using Script.IManager;
using Script.SelectPage;

namespace Script.PageState
{
    public class WeaponState : ISceneState
    {
        private readonly Dictionary<string, string> gameInfo;
        private SelectionMenu menu;

        public WeaponState(SceneStateController controller, Dictionary<string, string> info) : base(controller)
        {
            gameInfo = info;
            StateName = "WeaponState";
        }

        public override void StateBegin() => menu = SelectionMenu.Solo(m_Controller, gameInfo, Choice.Weapon, Choice.Pattern);
        public override void StateUpdate() => menu.Tick();
    }
}
