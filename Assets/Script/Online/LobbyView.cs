using Script.SelectPage;
using UnityEngine;
using UnityEngine.UI;
using Command = DreamNet.DuelScreen.Command;

namespace DreamNet
{
    public sealed class LobbyView : MonoBehaviour
    {
        [Header("未入房")]
        public GameObject Home, PracticeGroup, PlayerHelp;
        public InputField Nickname, Address;
        public Button Exit, Host, Join, Practice;
        public Text Error;

        [Header("连接 / 载入 / 等待回房")]
        public GameObject Waiting;
        public Text WaitingTitle, WaitingDetail, CancelTitle;
        public Button Cancel;

        [Header("房间")]
        public GameObject RoomPanel, TwoSeatHelp;
        public Button Leave, Angel, Demon, Loadout, StartMatch, Ready;
        public Text RoomTitle, RoomAddress, TeamHelp, Count, Status, LoadoutTitle, StartTitle, ReadyTitle;
        public GameObject AngelSelected, DemonSelected;
        public LobbySeat[] Seats;

        [Header("地图和双方规则")]
        public Button[] Maps;
        public GameObject[] MapSelected;
        public Text MapTitle, Duration;
        public Text[] Skills, Missions, How;

        private PlaySession session;
        private DuelScreen screen;
        private string address, loadoutCaption, startCaption;
        private bool host, pair, practice;
        private int map = -1, capacity, count;

        internal void Bind(MenuPage page, PlaySession play, DuelScreen actions)
        {
            session = play;
            screen = actions;
            loadoutCaption = LoadoutTitle.text;
            startCaption = StartTitle.text;
            Nickname.SetTextWithoutNotify(screen.Name);
            Address.SetTextWithoutNotify(screen.Address);
            Nickname.onValueChanged.AddListener(value => screen.Name = value);
            Address.onValueChanged.AddListener(value => screen.Address = value);
            Wire(page, Exit, Command.Exit);
            Wire(page, Host, Command.Host);
            Wire(page, Join, Command.Join);
#if UNITY_EDITOR || DREAMNET_CHECK
            Show(PlayerHelp, false);
            Show(PracticeGroup, true);
            Wire(page, Practice, Command.Practice);
#else
            Show(PracticeGroup, false);
            Show(PlayerHelp, true);
#endif
            Wire(page, Cancel, Command.Leave);
            Wire(page, Leave, Command.Leave);
            Wire(page, Angel, Command.Angel);
            Wire(page, Demon, Command.Demon);
            Wire(page, Maps[0], Command.Domino);
            Wire(page, Maps[1], Command.Swarm);
            Wire(page, Maps[2], Command.Tiles);
            Wire(page, Loadout, Command.Loadout);
            Wire(page, StartMatch, Command.Start);
            Wire(page, Ready, Command.Ready);
            Refresh();
        }

        private void Wire(MenuPage page, Button button, Command command)
        {
            page.Bind(button, () =>
            {
                if (!isActiveAndEnabled || !button.isActiveAndEnabled || !button.IsInteractable()) return;
                screen.Execute(command);
                if (isActiveAndEnabled) Refresh();
            });
        }

        private static void Show(GameObject panel, bool visible)
        {
            if (panel.activeSelf != visible) panel.SetActive(visible);
        }

        internal void Refresh()
        {
            Room room = session.Local;
            Match game = room.Game;
            Runner me = room.Me;
            bool home = screen.OnHome;
            bool seated = me != null && game.State == Phase.Lobby;
            Show(Home, home);
            Show(RoomPanel, seated);
            Show(Waiting, !home && !seated);
            if (home)
            {
                Error.text = session.Error;
                return;
            }
            if (!seated)
            {
                bool connecting = game == null || game.State == Phase.Lobby;
                bool result = !connecting && game.State == Phase.Result;
                WaitingTitle.text = connecting ? "正在连接房主…" : result ? "等待房主返回房间…" : "正在载入地图…";
                WaitingDetail.text = connecting ? room.Address : Labels.Title(game.Map);
                CancelTitle.text = connecting ? "取消连接" : "退出房间";
                Show(Cancel.gameObject, connecting || result);
                return;
            }

            if (capacity == 0 || host != room.IsHost || pair != session.LocalWindow ||
                practice != session.Practicing || address != room.Address)
            {
                host = room.IsHost;
                pair = session.LocalWindow;
                practice = session.Practicing;
                address = room.Address;
                RoomTitle.text = pair ? (host ? "左窗 · 房主" : "右窗 · 玩家") :
                    practice ? "本机陪练" : host ? "我的房间" : "联机房间";
                RoomAddress.text = pair ? "本机双窗   /   各选阵营 → 左窗选图 → 右窗准备 → 左窗开始" :
                    practice ? "编辑器试玩   /   选好阵营，陪练会加入另一方并准备" :
                    (host ? "房主 IP   " : "已连接   ") + address;
                MapTitle.text = host ? "选择地图" : "房主选择的地图";
                foreach (Button button in Maps) button.interactable = host;
                Show(StartMatch.gameObject, host);
                Show(Ready.gameObject, !host);
            }

            TeamHelp.text = practice ? "陪练自动换边" : me.Team == Side.None ? "每方最多 2 人" : "每方最多 2 人  ·  再点已选阵营可让位";
            Show(AngelSelected, me.Team == Side.Angel);
            Show(DemonSelected, me.Team == Side.Demon);
            Angel.interactable = me.Team == Side.Angel || game.Count(Side.Angel) < 2;
            Demon.interactable = me.Team == Side.Demon || game.Count(Side.Demon) < 2;
            int seats = (practice || pair) && game.Get(3) == null && game.Get(4) == null ? 2 : 4;
            int players = game.Count();
            if (capacity != seats || count != players)
            {
                capacity = seats;
                count = players;
                Count.text = "队伍    " + count + " / " + capacity;
                Show(TwoSeatHelp, capacity == 2);
                for (int i = 0; i < Seats.Length; i++) Show(Seats[i].gameObject, i < capacity);
            }
            for (int i = 0; i < seats; i++) Seats[i].Refresh(game.Players[i], me.Id, screen.LoadoutTitle);
            if (map != (int)game.Map) RefreshMap(game.Map);

            string note = me.HintTime > 0 ? me.Hint : game.Notice;
            Status.text = string.IsNullOrEmpty(note) ? "Q 地图能力    ·    倒地 2 秒后复活" : note;
            Loadout.interactable = !room.SelectionPending;
            LoadoutTitle.text = room.SelectionPending ? "正在确认…" : loadoutCaption;
            if (host)
            {
                string reason = game.StartBlock;
                StartMatch.interactable = string.IsNullOrEmpty(reason);
                StartTitle.text = StartMatch.interactable ? startCaption : reason;
            }
            else
            {
                Ready.interactable = me.Team != Side.None && !room.SelectionPending;
                ReadyTitle.text = room.SelectionPending ? "等待房主确认配置" :
                    me.Team == Side.None ? "请先选择阵营" : me.Ready ? "取消准备" : "准备";
            }
        }

        private void RefreshMap(Arena arena)
        {
            map = (int)arena;
            Duration.text = SceneRules.Duration(arena);
            for (int i = 0; i < Maps.Length; i++) Show(MapSelected[i], i == map);
            for (int i = 0; i < 2; i++)
            {
                Side side = i == 0 ? Side.Angel : Side.Demon;
                Skills[i].text = Labels.Team(side) + "   /   Q · " + SceneRules.Skill(arena, side);
                Missions[i].text = SceneRules.Mission(arena, side);
                How[i].text = SceneRules.How(arena, side);
            }
        }
    }
}
