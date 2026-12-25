using Script.IManager;
using Script.SelectPage;
using UnityEngine;

namespace Script.PageState
{
    public class MainMenuState : ISceneState
    {
        private MenuPage page;
        private bool leaving;

        public MainMenuState(SceneStateController controller) : base(controller)
        {
            StateName = "MainMenuState";
        }

        public override void StateBegin()
        {
            if (DreamNet.OnlineView.LocalPairPending) return;
            page = MenuPage.Scene();
            var view = page.GetComponent<MainMenuView>();
            page.Bind(view.start, () => Switch(new SelectState(m_Controller), "SelectState"));
            page.Bind(view.online, Online);
            page.Bind(view.exit, Exit);
        }

        public override void StateUpdate()
        {
            if (DreamNet.OnlineView.LocalPairPending) Online();
        }

        private void Online() => Switch(new OnlineState(m_Controller), null);

        private void Switch(ISceneState next, string scene)
        {
            if (leaving) return;
            leaving = true;
            page?.Seal();
            m_Controller.SetState(next, scene);
        }

        private static void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
