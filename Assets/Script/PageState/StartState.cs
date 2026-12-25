using Script.IManager;

namespace Script.PageState
{
    public class StartState : ISceneState
    {
        public StartState(SceneStateController Controller) : base(Controller)
        {
            this.StateName = "StartState";
        }
        
        //开始
        public override void StateBegin()
        {
            if (!DreamNet.OnlineView.LocalPairPending && UnityEngine.Object.FindObjectOfType<Script.SelectPage.MenuPage>() != null)
                Script.SelectPage.MenuPage.Scene();
        }
        
        //更新
        public override void StateUpdate()
        {
            m_Controller.SetState(new MainMenuState(m_Controller), "MainMenuState");
        }
    }
}