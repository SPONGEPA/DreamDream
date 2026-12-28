using System.Collections.Generic;
using Script.IManager;
using Script.SelectPage;
using UnityEngine;

namespace Script.PageState
{
    public class SelectState : ISceneState
    {
        private readonly Dictionary<string, string> gameInfo;
        private MenuPage page;
        private ReadyView view;
        private ReadyCard[] cards;
        private int focus = -1, opened;
        private bool leaving;

        public SelectState(SceneStateController controller) : this(controller, new Dictionary<string, string>
        {
            { "mapname", "CockroachesSea" }, { "charactername", "Light" },
            { "weaponname", "ShotGun3" }, { "bulletname", "NormalBullet" }
        }) { }

        public SelectState(SceneStateController controller, Dictionary<string, string> newGameInfo) : base(controller)
        {
            StateName = "SelectState";
            gameInfo = newGameInfo;
        }

        public override void StateBegin()
        {
            opened = Time.frameCount;
            page = MenuPage.Scene();
            view = page.GetComponent<ReadyView>();
            cards = new[] { view.role, view.equipment, view.map };
            bool wasDemon = gameInfo.TryGetValue("soloRace", out var savedRace) && savedRace == "2";
            var equipment = new ChoiceRow(Choice.Weapon, gameInfo);
            var pattern = new ChoiceRow(Choice.Pattern, gameInfo);
            var map = new ChoiceRow(Choice.Map, gameInfo);
            view.equipment.Show(equipment.Current, pattern.Current?.Title);
            void Choose(bool demon)
            {
                gameInfo["soloRace"] = demon ? "2" : "1";
                var role = new ChoiceRow(Choice.Character, gameInfo);
                role.Apply(gameInfo);
                view.start.interactable = role.Current != null && map.Current != null && equipment.Current != null && pattern.Current != null;
                view.angelMark.SetActive(!demon);
                view.demonMark.SetActive(demon);
                view.role.Show(role.Current, demon ? "梦恶魔   /   对手：梦天使 AI" : "梦天使   /   对手：梦恶魔 AI");
                if (demon) view.role.preview.Show(role.Current, true);
                view.map.Show(map.Current, map.Current?.Summary(demon));
            }
            page.Bind(view.angel, () => Choose(false));
            page.Bind(view.demon, () => Choose(true));
            Choose(wasDemon);
            page.Bind(view.role.button, () => Go(new CharactorState(m_Controller, gameInfo), "CharactorState"));
            page.Bind(view.equipment.button, () => Go(new WeaponState(m_Controller, gameInfo), "WeaponState"));
            page.Bind(view.map.button, () => Go(new MapState(m_Controller, gameInfo), "MapState"));
            page.Bind(view.back, Back);
            page.Bind(view.start, BeginBattle);
            if (view.start.interactable)
            {
                equipment.Apply(gameInfo);
                map.Apply(gameInfo);
                pattern.Apply(gameInfo);
            }
            else view.guide.text = "当前配置不完整，暂时不能开始";
            Focus();
        }

        private void Focus()
        {
            view.startFocus.SetActive(focus < 0);
            for (int i = 0; i < cards.Length; i++) cards[i].focus.SetActive(i == focus);
        }

        private void Back() => Go(new MainMenuState(m_Controller), "MainMenuState");

        private void BeginBattle()
        {
            if (!leaving && view.start.interactable) Go(new BattleState(m_Controller, gameInfo), "BattleState");
        }

        private void Go(ISceneState state, string scene)
        {
            if (leaving) return;
            leaving = true;
            page.Seal();
            m_Controller.SetState(state, scene);
        }

        public override void StateUpdate()
        {
            if (leaving || opened == Time.frameCount) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Back(); return; }
            if (Input.GetKeyDown(KeyCode.Q)) view.angel.onClick.Invoke();
            if (Input.GetKeyDown(KeyCode.E)) view.demon.onClick.Invoke();
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (focus < 0) BeginBattle();
                else cards[focus].button.onClick.Invoke();
                return;
            }
            bool left = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
            bool right = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
            if (!left && !right) return;
            focus = (focus + (left ? 4 : 2)) % 4 - 1;
            Focus();
        }
    }
}
