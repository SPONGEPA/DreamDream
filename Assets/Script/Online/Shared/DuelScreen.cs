using System;
using System.Collections.Generic;
using C = DreamNet.Palette;

namespace DreamNet
{
    public sealed class DuelScreen
    {
        public enum Command { None, Exit, Host, Join, Duo, Leave, Cancel, Ask, Angel, Demon, Domino, Swarm, Tiles, Start, Ready, Again, Practice, Loadout }

        public Action OpenLoadout;
        public Func<Runner, string> LoadoutTitle;

        private struct Hit
        {
            public int X, Y, W, H;
            public Command Action;
            public bool Inside(float x, float y) { return x >= X && y >= Y && x < X + W && y < Y + H; }
        }

        private readonly List<Hit> hits = new List<Hit>(16);
        private readonly PlaySession session;
        private readonly Action exit;
        private DuelCanvas g;
        private Room Room { get { return session.Local; } }
        private bool duo { get { return session.Duo; } }
        public bool Confirming { get; private set; }
        public string Name = "旅梦人", Address = "127.0.0.1";
        public bool InGame { get { return Room.Game != null && Room.Game.State != Phase.Lobby; } }
        public bool OnHome { get { return Room.Game == null && !Room.Connecting; } }

        public DuelScreen(PlaySession session, Action exit)
        {
            this.session = session;
            this.exit = exit;
        }

        public bool HasAction(float x, float y) { return At(x, y) != Command.None; }

        private Command At(float x, float y)
        {
            for (int i = hits.Count - 1; i >= 0; i--) if (hits[i].Inside(x, y)) return hits[i].Action;
            return Command.None;
        }

        public void Escape()
        {
            if (InGame && Room.Game.State != Phase.Result) Confirming = !Confirming;
            else if (!OnHome) session.Leave();
            else exit();
            hits.Clear();
        }

        public void Click(float x, float y)
        {
            Execute(At(x, y));
        }

        public void Execute(Command cmd)
        {
            if (cmd == Command.None) return;
            hits.Clear();
            switch (cmd)
            {
                case Command.Exit: exit(); break;
                case Command.Host: session.Host(Name); break;
                case Command.Join: session.Join(Name, Address); break;
                case Command.Duo: session.OpenDuo(Name); break;
#if UNITY_EDITOR || DREAMNET_CHECK
                case Command.Practice: session.OpenPractice(Name); break;
#endif
                case Command.Leave: Confirming = false; session.Leave(); break;
                case Command.Ask: Confirming = true; break;
                case Command.Cancel: Confirming = false; break;
                case Command.Angel:
                case Command.Demon:
                    Side side = cmd == Command.Angel ? Side.Angel : Side.Demon;
                    if (Room.Me != null) Room.Choose(!duo && Room.Me.Team == side ? Side.None : side);
                    break;
                case Command.Domino: Room.Pick(Arena.Domino); break;
                case Command.Swarm: Room.Pick(Arena.Swarm); break;
                case Command.Tiles: Room.Pick(Arena.Tiles); break;
                case Command.Start: Room.Start(); break;
                case Command.Ready: if (Room.Me != null) Room.SetReady(!Room.Me.Ready); break;
                case Command.Again: Room.Rematch(); break;
                case Command.Loadout:
                    if (Room.SceneBattle && Room.Game != null && Room.Game.State == Phase.Lobby && !Room.SelectionPending && OpenLoadout != null)
                        OpenLoadout();
                    break;
            }
        }

        private void Button(int x, int y, int w, int h, string title, Command cmd, int color = C.Raised, bool enabled = true, int font = 17)
        {
            bool bright = color != C.Raised && color != C.Card;
            int bg = enabled ? color : C.Edge;
            if (enabled)
            {
                Hit hit = new Hit { X = x, Y = y, W = w, H = h, Action = cmd };
                hits.Add(hit);
                if (hit.Inside(g.MouseX, g.MouseY)) bg = C.Mix(bg, C.Paper, bright ? 0.18f : 0.13f);
            }
            g.Box(x, y, w, h, bg, 10);
            g.Center(title, x, y, w, h, font, !enabled ? C.Mist : bright ? C.Ink : C.Paper, true);
        }

        public void Draw(DuelCanvas canvas, string exitTitle)
        {
            g = canvas;
            hits.Clear();
            if (!InGame || Room.Game.State == Phase.Result) Confirming = false;
            if (InGame && Room.SceneBattle)
            {
                g.Box(0, 0, 1280, 720, C.Ink);
                if (Room.Game.State == Phase.Result)
                {
                    g.Center("等待房主返回房间…", 0, 290, 1280, 72, 30, C.Paper, true);
                    Button(525, 405, 230, 50, "退出房间", Command.Leave);
                }
                else g.Center("正在载入 " + Labels.Title(Room.Game.Map) + "…", 0, 320, 1280, 72, 30, C.Paper, true);
            }
            else if (InGame) DrawMatch(Room.Game);
            else
            {
                g.Box(0, 0, 1280, 720, C.Ink);
                for (int i = 0; i < 72; i++)
                {
                    float light = 0.26f + 0.18f * (float)Math.Sin(i * 1.6 + g.Time);
                    g.Dot((31 + 151 * i) % 1272, (37 + 317 * i) % 715, 1 + i % 2, C.Mix(C.Ink, C.Mist, light));
                }
                if (Room.Game != null) DrawLobby(Room.Game);
                else if (Room.Connecting)
                {
                    g.Center("正在连接房主…", 0, 260, 1280, 75, 30, C.Paper, true);
                    g.Center(Room.Address, 0, 333, 1280, 38, 20, C.Angel);
                    Button(525, 405, 230, 50, "取消连接", Command.Leave);
                }
                else DrawHome(exitTitle);
            }
            g = null;
        }

        private void DrawHome(string exitTitle)
        {
            g.Dot(350, 382, 264, 0x121F36);
            g.Dot(350, 382, 226, 0x172842);
            g.Dot(350, 382, 199, 0x1C304D);
            g.Dot(566, 257, 18, C.Gold);
            g.Dot(573, 250, 15, 0x121F36);
            g.Text("D R E A M   /   D U E L", 64, 46, 410, 36, 17, C.Angel, true);
            g.Center("梦境对决", 30, 108, 640, 92, 64, C.Paper, true);
            g.Center("梦天使    ×    梦恶魔     /     2 – 4 人联机", 30, 196, 640, 44, 20, C.Mist);
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 7; col++)
                {
                    float w = 57 + row * 7;
                    float bx = 350 + (col - 3.5f) * w, by = 376 + row * 38;
                    int tile = (row + col) % 2 == 0 ? 0x627E9E : 0x304462;
                    if (col <= 1 && row >= 2) tile = 0x58B2C5;
                    if (col >= 5 && row <= 2) tile = 0xBA647E;
                    g.Box(bx, by + 9, w - 4, 34, C.Ink, 7);
                    g.Box(bx, by, w - 4, 34, tile, 7);
                }
            }
            g.Box(165, 413, 110, 23, C.Ink, 11);
            g.Box(425, 413, 110, 23, C.Ink, 11);
            float bob = (float)Math.Sin(g.Time * 2.3) * 5;
            g.Avatar(220, 363 + bob, 57, Side.Angel);
            g.Avatar(480, 363 - bob, 57, Side.Demon);
            g.Center("VS", 300, 284, 100, 108, 30, C.Gold, true);
            for (int i = 0; i < 3; i++)
            {
                g.MapIcon((Arena)i, 163 + 182 * i, 601, 11);
                g.Center(Labels.Title((Arena)i), 83 + 182 * i, 627, 160, 36, 17, C.Mist, true);
            }
            g.Box(696, 42, 533, 636, C.Card, 24);
            g.Text("进入梦境", 738, 72, 305, 55, 32, C.Paper, true);
            Button(1071, 82, 116, 37, exitTitle, Command.Exit, C.Raised, true, 15);
            g.Text("你的昵称", 738, 142, 430, 30, 16, C.Mist);
            g.Box(737, 179, 450, 51, C.Ink, 9);
            Name = g.Field(false, Name, 752, 185, 420, 39);
            Button(737, 248, 450, 52, "创建局域网房间", Command.Host, C.Angel);
            g.Text("加入已有房间   /   输入房主 IPv4 地址", 738, 322, 450, 34, 16, C.Mist);
            g.Box(737, 364, 290, 51, C.Ink, 9);
            Address = g.Field(true, Address, 751, 370, 263, 39);
            Button(1039, 364, 148, 51, "加入房间", Command.Join);
            g.Text("同机多开用 127.0.0.1，局域网使用房主显示的地址。", 738, 424, 455, 31, 15, C.Mist);
            g.Box(737, 472, 450, 1, C.Edge);
            if (Room.SceneBattle)
            {
#if UNITY_EDITOR || DREAMNET_CHECK
                Button(737, 497, 450, 52, "单人试玩  ·  本机陪练", Command.Practice, C.Gold);
                g.Center("仅编辑器可用  ·  陪练自动选另一方并准备", 731, 557, 462, 32, 16, C.Mist);
#else
                g.Center("每位玩家使用一个游戏窗口", 731, 494, 462, 46, 20, C.Paper, true);
                g.Center("选好阵营后，其他玩家准备，房主开始对局", 731, 546, 462, 34, 16, C.Mist);
#endif
            }
            else
            {
                Button(737, 497, 450, 52, "同屏双人试玩", Command.Duo, C.Gold);
                g.Center("一台电脑、一副键盘，直接测试双方能力", 731, 557, 462, 32, 16, C.Mist);
            }
            if (session.Error.Length > 0)
                g.Center(session.Error, 708, 594, 509, 58, 15, C.Demon, true);
            else g.Center(Room.SceneBattle ? "WASD 移动  ·  鼠标瞄准与射击  ·  Q 地图能力" : "WASD  +  E      /      方向键  +  Shift", 728, 594, 467, 48, 16, C.Gold, true);
        }

        private void DrawLobby(Match m)
        {
            bool host = Room.IsHost;
            bool practice = session.Practicing;
            bool pair = session.LocalWindow;
            int seats = duo || ((practice || pair) && m.Get(3) == null && m.Get(4) == null) ? 2 : 4;
            Runner me = Room.Me;
            string title = pair ? (host ? "左窗 · 房主" : "右窗 · 玩家") :
                practice ? "本机陪练" : duo ? "同屏双人" : host ? "我的房间" : "联机房间";
            g.Text(title, 50, 20, 260, 62, 32, C.Paper, true);
            string address = pair ? "本机双窗   /   各选阵营 → 左窗选图 → 右窗准备 → 左窗开始" :
                practice ? "编辑器试玩   /   选好阵营，陪练会加入另一方并准备" :
                duo ? "P1 选择阵营，P2 自动加入另一方" : (host ? "房主 IP   " : "已连接   ") + Room.Address;
            g.Text(address, 278, 22, 796, 58, address.Length > 60 ? 13 : 17, C.Angel);
            Button(1090, 31, 143, 42, "退出房间", Command.Leave);
            g.Box(46, 100, 570, 506, C.Card, 19);
            g.Text("选择阵营", 72, 117, 305, 46, 23, C.Paper, true);
            string teamHelp = practice ? "陪练自动换边" : duo ? "P2 自动换边" : me.Team == Side.None ? "每方最多 2 人" : "每方最多 2 人  ·  再点已选阵营可让位";
            g.Text(teamHelp, 233, 117, 354, 46, 16, C.Mist, false, 2);
            for (int n = 0; n < 2; n++)
            {
                Side side = n == 0 ? Side.Angel : Side.Demon;
                bool selected = me.Team == side;
                int x = 72 + n * 265;
                string caption = (selected ? "已选  ·  " : "") + Labels.Team(side);
                Button(x, 175, 251, 62, caption, n == 0 ? Command.Angel : Command.Demon, selected ? C.Team(side) : C.Raised, selected || m.Count(side) < 2);
                g.Avatar(x + 29, 208, 14, side);
            }
            bool personal = Room.SceneBattle && OpenLoadout != null && LoadoutTitle != null;
            g.Text("队伍   " + m.Count() + " / " + seats, 73, 247, 420, 36, 19, C.Mist, true);
            int row = personal ? (seats == 2 ? 117 : 69) : 59;
            for (int i = 0; i < seats; i++)
            {
                Runner p = m.Players[i];
                int y = personal ? 288 + i * (row + 7) : 300 + i * 69;
                g.Box(72, y, 516, row, C.Ink, 10);
                if (p == null) { g.Text("等待玩家加入…", 95, y, 404, row, 18, C.Muted); continue; }
                int tint = C.Team(p.Team);
                int font = personal && seats == 2 ? 22 : 18;
                g.Text("P" + p.Id, 88, y, 47, row, font, tint, true);
                int first = personal ? row / 2 + 3 : row;
                g.Text(p.Name + (p.Id == me.Id ? "  ·  我" : ""), 138, y, 239, first, p.Name.Length > 7 ? 17 : font, C.Paper, true);
                if (personal) g.Text(LoadoutTitle(p), 138, y + first - 3, 317, row - first, font - 1, C.Mist);
                g.Text(Labels.Team(p.Team), 381, y, 90, first, font, tint);
                g.Text(p.Id == 1 ? "房主" : p.Ready ? "已准备" : "未准备", 466, y, 102, row, font, p.Id == 1 ? C.Gold : p.Ready ? C.Angel : C.Muted, true, 2);
            }
            if (duo)
            {
                g.Text("P1   WASD 移动      E 技能      空格 推牌", 82, 458, 495, 45, 18, C.Paper);
                g.Text("P2   方向键移动    Shift 技能    Enter 推牌", 82, 506, 495, 45, 18, C.Paper);
            }
            g.Box(636, 100, 598, 506, C.Card, 19);
            g.Text(host ? "选择地图" : "房主选择的地图", 664, 117, 309, 46, 23, C.Paper, true);
            string duration = Room.SceneBattle ? SceneRules.Duration(m.Map) : Board.Duration(m.Map) + " 秒 / 局";
            g.Text(duration, 1020, 117, 185, 46, 16, C.Mist, false, 2);
            for (int i = 0; i < 3; i++)
            {
                int x = 664 + i * 184;
                bool active = (int)m.Map == i;
                if (active) g.Box(x - 2, 173, 176, 107, C.Gold, 14);
                if (host) Button(x, 175, 172, 103, "", (Command)((int)Command.Domino + i));
                else g.Box(x, 175, 172, 103, C.Raised, 11);
                g.MapIcon((Arena)i, x + 86, 207, 11);
                g.Center(Labels.Title((Arena)i), x, 232, 172, 35, 18, active ? C.Gold : C.Paper, true);
            }
            for (int i = 0; i < 2; i++)
            {
                Side side = (Side)(i + 1);
                int y = 298 + i * 145;
                g.Box(664, y, 540, 130, C.Ink, 12);
                if (Room.SceneBattle)
                {
                    g.Text(Labels.Team(side) + "   /   Q · " + SceneRules.Skill(m.Map, side), 685, y + 7, 493, 40, 18, C.Team(side), true);
                    g.Text(SceneRules.Mission(m.Map, side), 686, y + 46, 497, 33, 17, C.Paper);
                    g.Text(SceneRules.How(m.Map, side), 686, y + 80, 497, 33, 16, C.Mist);
                    continue;
                }
                g.Text(Labels.Team(side) + "   /   " + Labels.Skill(m.Map, side), 685, y + 7, 493, 40, 18, C.Team(side), true);
                bool second = duo && me.Team != side;
                string mission = Labels.Mission(m.Map, side);
                if (second) mission = mission.Replace("空格", "Enter");
                g.Text(mission, 686, y + 46, 497, 33, 18, C.Paper);
                g.Text((second ? "Shift  " : "E  ") + Labels.How(m.Map, side), 686, y + 80, 497, 33, 16, C.Mist);
            }
            string note = me.HintTime > 0 ? me.Hint : m.Notice;
            if (Room.SceneBattle && note.Length == 0) note = "WASD 移动　鼠标瞄准　左键射击　Q 地图能力　倒地 2 秒后复活";
            if (note.Length == 0) note = duo ? "两位玩家共用一块屏幕。准备好后点击开始对局。" : m.Count() == 3 ? "三人局：单人方移速提高，技能冷却缩短。" : "WASD / 方向键移动     E 释放技能     空格 启动连锁";
            if (personal)
            {
                Button(48, 625, 283, 57, Room.SelectionPending ? "正在确认…" : "我的角色与武器", Command.Loadout,
                    C.Angel, !Room.SelectionPending, 23);
                string status = me.HintTime > 0 ? me.Hint : m.Notice;
                if (status.Length == 0) status = "Q 地图能力    ·    倒地 2 秒后复活";
                g.Center(status, 341, 623, 508, 61, status.Length > 25 ? 16 : 19, C.Mist);
            }
            else g.Text(note, 51, 623, 788, 61, 17, C.Mist);
            if (host)
            {
                string reason = m.StartBlock;
                Button(863, 625, 371, 57, reason.Length == 0 ? "开始对局" : reason, Command.Start, C.Gold, reason.Length == 0);
            }
            else Button(863, 625, 371, 57, Room.SelectionPending ? "等待房主确认配置" : me.Team == Side.None ? "请先选择阵营" : me.Ready ? "取消准备" : "准备",
                Command.Ready, me.Ready ? C.Raised : C.Angel, me.Team != Side.None && !Room.SelectionPending, 22);
        }

        private void DrawMatch(Match m)
        {
            g.Box(0, 0, 1280, 65, C.Ink);
            g.Box(0, 65, 21, 630, C.Ink);
            g.Box(947, 65, 333, 630, C.Ink);
            g.Box(0, 695, 1280, 25, C.Ink);
            g.Stage(m, Room.LocalId, duo);
            g.Text(Labels.Title(m.Map), 29, 9, 200, 47, 27, C.Paper, true);
            int time = m.State == Phase.Countdown ? Board.Duration(m.Map) * Match.Rate : m.Remaining;
            g.Center(Labels.Score(m), 210, 9, 530, 48, 20, C.Paper, true);
            g.Text(Labels.Clock(time), 744, 6, 188, 53, 31, time <= 10 * Match.Rate ? C.Demon : C.Gold, true, 2);
            g.Text("第 " + m.Round + " 局", 972, 11, 134, 45, 18, C.Mist, true);
            Button(1117, 14, 137, 38, "退出  Esc", Command.Ask, C.Raised, true, 15);
            if (m.Map == Arena.Domino)
            {
                g.Center("S", DuelCanvas.X(Board.Start.X) - 20, DuelCanvas.Y(Board.Start.Z) - 33, 40, 46, 20, C.Ink, true);
                g.Center("T", DuelCanvas.X(Board.Finish.X) - 20, DuelCanvas.Y(Board.Finish.Z) - 38, 40, 46, 20, C.Ink, true);
            }
            foreach (Runner p in m.Players)
            {
                if (p == null) continue;
                float x = DuelCanvas.X(p.X), y = DuelCanvas.Y(p.Z);
                int color = C.Team(p.Team);
                bool mine = p.Id == Room.LocalId || duo;
                float badgeY = y < 124 ? y + 27 : y - 62;
                g.Box(x - 18, badgeY, 36, 23, mine ? color : C.Ink, 6);
                g.Center("P" + p.Id, x - 18, badgeY, 36, 23, 14, mine ? C.Ink : color, true);
            }
            if (duo)
            {
                DrawRole(m, m.Get(1), 74, "WASD", "E", "空格");
                DrawRole(m, m.Get(2), 363, "方向键", "Shift", "Enter");
            }
            else
            {
                DrawRole(m, Room.Me, 74, "WASD / 方向键", "E", "空格");
                g.Box(966, 363, 289, 279, C.Card, 15);
                g.Text("在场玩家", 987, 374, 244, 45, 17, C.Mist, true);
                int index = 0;
                foreach (Runner p in m.Players)
                {
                    if (p == null) continue;
                    int ry = 422 + index++ * 51;
                    g.Text("P" + p.Id, 986, ry, 45, 39, 16, C.Team(p.Team), true);
                    g.Text(p.Name, 1025, ry, 159, 39, 15, C.Paper);
                    g.Text(Labels.Team(p.Team), 1183, ry, 62, 39, 15, C.Team(p.Team));
                }
            }
            g.Center(m.Map == Arena.Tiles ? "格色永久保留  ·  可反复覆盖" : m.Map == Arena.Domino ? "金牌保护 10 秒  ·  连锁期间锁牌" : "20 只自然刷新  ·  分裂不占配额", 952, 656, 320, 36, 15, C.Mist);
            if (m.State == Phase.Countdown)
            {
                g.Box(334, 315, 300, 125, C.Ink, 18);
                g.Center("准备进入梦境", 334, 324, 300, 40, 17, C.Mist);
                g.Center(((m.Remaining + Match.Rate - 1) / Match.Rate).ToString(), 334, 361, 300, 70, 52, C.Gold, true);
            }
            if (m.State == Phase.Result || Confirming) DrawDialog(m);
        }

        private void DrawRole(Match m, Runner p, int y, string move, string cast, string launch)
        {
            if (p == null) return;
            int tint = C.Team(p.Team);
            g.Box(966, y, 289, 277, C.Card, 15);
            g.Avatar(1005, y + 40, 17, p.Team);
            g.Text("P" + p.Id + "   " + Labels.Team(p.Team), 1041, y + 14, 200, 46, 21, tint, true);
            string mission = Labels.Mission(m.Map, p.Team);
            if (m.Map == Arena.Domino && p.Team == Side.Angel) mission = "补通一路，回到 S 发起连锁";
            g.Text(mission, 982, y + 70, 260, 28, 15, C.Paper, true);
            g.Box(982, y + 111, 257, 49, p.Cooldown == 0 ? tint : C.Raised, 9);
            int fg = p.Cooldown == 0 ? C.Ink : C.Mist;
            g.Text(cast + "  " + Labels.Skill(m.Map, p.Team), 995, y + 111, 168, 49, 17, fg, true);
            g.Text(Labels.Cooldown(p), 1160, y + 111, 65, 49, 16, fg, true, 2);
            g.Text(move + "  移动", 983, y + 168, 258, 30, 16, C.Mist);
            string help = Labels.How(m.Map, p.Team);
            if (m.Map == Arena.Domino && p.Team == Side.Angel) help = launch + "  在 S 启动连锁";
            g.Text(help, 983, y + 199, 260, 30, 14, C.Mist);
            string note = Labels.Prompt(m, p);
            if (note == Labels.Mission(m.Map, p.Team)) note = p.Team == Side.Angel ? "追随蓝色光环" : "追随红色双角";
            if (m.Map == Arena.Domino && p.Team == Side.Angel) note = note.Replace("空格", launch);
            g.Text(note, 983, y + 233, 260, 28, 14, C.Gold);
        }

        private void DrawDialog(Match m)
        {
            hits.Clear();
            bool done = m.State == Phase.Result;
            int accent = done ? C.Team(m.Winner) : C.Gold;
            g.Box(216, 227, 536, 290, accent, 21);
            g.Box(218, 229, 532, 286, C.Ink, 20);
            g.Center(done ? Labels.Title(m.Map) + "    /    本局结束" : "退出后无法重连本局", 234, 247, 500, 37, 17, C.Mist);
            g.Center(done ? Labels.Result(m) : "确定离开对局？", 232, 290, 504, 62, 35, accent, true);
            string reason = Room.IsHost ? "房间将关闭，其他玩家会断开连接。" : "本局将取消，其他玩家返回房间。";
            g.Center(done ? m.Notice : reason, 232, 355, 504, 42, 18, C.Paper);
            Button(250, 425, 177, 55, "退出房间", Command.Leave);
            if (!done) Button(444, 425, 272, 55, "继续对局", Command.Cancel, C.Gold);
            else Button(444, 425, 272, 55, Room.IsHost ? "返回房间  /  换图" : "等待房主返回房间", Command.Again, C.Gold, Room.IsHost);
        }
    }
}
