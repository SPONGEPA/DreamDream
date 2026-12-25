using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using DreamNet;

namespace DreamOnlineWin.Tests
{
    internal static class ScreenChecks
    {
        private static int checks;
        private static bool previews;
        private static readonly Controls Idle = new Controls();

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException(name);
            checks++;
        }

        private static void Draw(WinCanvas canvas, DuelScreen screen, string name, int width = 1280, int height = 720)
        {
            using (var image = new Bitmap(width, height))
            using (Graphics graphics = Graphics.FromImage(image))
            {
                canvas.Render(graphics, width, height, 1.28, screen);
                int filled = 0;
                for (int x = 10; x < width; x += 17)
                    for (int y = 10; y < height; y += 17)
                        if (image.GetPixel(x, y).ToArgb() != WinCanvas.Tint(Palette.Ink).ToArgb()) filled++;
                Check(filled > width * height / 2300, "blank screen: " + name);
                if (previews && name.Length > 0)
                    image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "preview-" + name + ".png"), ImageFormat.Png);
            }
        }

        private static void Click(WinCanvas canvas, DuelScreen screen, int x, int y)
        {
            canvas.Pointer((int)(canvas.OffsetX + canvas.Scale * x), (int)(canvas.OffsetY + canvas.Scale * y));
            Check(screen.HasAction(canvas.MouseX, canvas.MouseY), "missing action at " + x + "," + y);
            screen.Click(canvas.MouseX, canvas.MouseY);
            canvas.MouseX = canvas.MouseY = -1;
        }

        private static void WaitUntil(PlaySession s, Func<bool> condition, string label)
        {
            for (int n = 0; n < 140 && !condition(); n++)
            {
                s.Pump(0.05, Idle, Idle);
                Thread.Sleep(2);
            }
            Check(condition(), label + " / " + s.Error);
        }

        private static void DuoScreens()
        {
            using (var s = new PlaySession())
            using (var canvas = new WinCanvas())
            {
                bool exit = false;
                var screen = new DuelScreen(s, delegate { exit = true; });
                Draw(canvas, screen, "home");
                screen.Address = "invalid";
                Click(canvas, screen, 1098, 389);
                Check(screen.OnHome && s.Error.Length > 0, "invalid address should show error");
                screen.Address = "127.0.0.1";
                Draw(canvas, screen, "", 800, 600);
                Click(canvas, screen, 945, 525);
                WaitUntil(s, () => s.Local.Game != null && s.Local.Game.StartBlock == "", "duo not ready");
                Match m = s.Local.Game;
                Check(s.Duo && m.Count() == 2 && m.Get(2).Team == Side.Demon, "duo defaults");
                Draw(canvas, screen, "duo");
                Click(canvas, screen, 436, 201);
                WaitUntil(s, () => m.StartBlock == "" && m.Get(2).Team == Side.Angel, "P2 did not swap teams");
                Check(m.Get(1).Team == Side.Demon, "P1 did not change team");
                Draw(canvas, screen, "");
                Click(canvas, screen, 199, 201);
                WaitUntil(s, () => m.StartBlock == "" && m.Get(2).Team == Side.Demon, "P2 did not swap back");
                foreach (Arena map in new[] { Arena.Tiles, Arena.Domino, Arena.Swarm })
                {
                    Draw(canvas, screen, "");
                    Click(canvas, screen, 745 + (int)map * 184, 220);
                    WaitUntil(s, () => m.Map == map && m.StartBlock == "", "map not ready");
                    Draw(canvas, screen, "", 1040, 660);
                    Click(canvas, screen, 1056, 650);
                    Check(m.State == Phase.Countdown, "start button");
                    Draw(canvas, screen, "");
                    WaitUntil(s, () => m.State == Phase.Playing, "countdown did not finish");
                    for (int i = 0; i < 12; i++)
                    {
                        s.Pump(0.05, new Controls(1, 0, i == 6, false), new Controls(-1, 0, i == 6, false));
                        Thread.Sleep(2);
                    }
                    Check(m.Get(1).X > 4 && m.Get(2).X < 20, "independent controls");
                    if (map == Arena.Tiles) Check(m.Get(1).Cooldown > 0 && m.Get(2).Cooldown > 0, "dual ability keys");
                    int ticks = map == Arena.Domino ? 265 : 11;
                    for (int i = 0; i < ticks; i++) s.Pump(0.05, Idle, Idle);
                    Draw(canvas, screen, map.ToString());
                    Click(canvas, screen, 1192, 28);
                    Draw(canvas, screen, "");
                    Check(screen.Confirming && !screen.HasAction(1192, 28), "exit overlay must block game buttons");
                    Click(canvas, screen, 579, 448);
                    Check(!screen.Confirming, "resume failed");
                    m.Remaining = 1;
                    s.Pump(0.1, Idle, Idle);
                    Check(m.State == Phase.Result, "no results dialog");
                    Draw(canvas, screen, map == Arena.Tiles ? "result" : "");
                    Click(canvas, screen, 568, 447);
                    WaitUntil(s, () => m.State == Phase.Lobby && m.StartBlock == "", "rematch readiness");
                }
                Draw(canvas, screen, "");
                Click(canvas, screen, 1144, 50);
                Check(screen.OnHome && !s.Duo, "duo not closed");
                Draw(canvas, screen, "");
                Click(canvas, screen, 1105, 99);
                Check(exit, "exit button");
            }
        }

        private static void NetworkScreens()
        {
            using (var a = new PlaySession())
            using (var b = new PlaySession())
            using (var canvas = new WinCanvas())
            {
                var host = new DuelScreen(a, delegate { });
                var guest = new DuelScreen(b, delegate { });
                Check(a.Local.Host("房主", 0, true), "cannot open local test host");
                Check(b.Local.Join("来客", "127.0.0.1", a.Local.Port), "cannot join local test host");
                Action tick = delegate { a.Pump(0.05, Idle, Idle); b.Pump(0.05, Idle, Idle); Thread.Sleep(2); };
                for (int i = 0; i < 110 && b.Local.Game == null; i++) tick();
                Check(b.Local.Me != null, "guest not connected");
                Draw(canvas, host, "");
                Click(canvas, host, 206, 210);
                Draw(canvas, guest, "");
                Check(!guest.HasAction(750, 220) && !guest.HasAction(1050, 652), "guest has host buttons");
                Click(canvas, guest, 448, 210);
                for (int i = 0; i < 70 && b.Local.Me.Team == Side.None; i++) tick();
                Draw(canvas, guest, "");
                Click(canvas, guest, 1050, 652);
                for (int i = 0; i < 70 && a.Local.Game.StartBlock != ""; i++) tick();
                Draw(canvas, host, "lobby");
                Click(canvas, host, 1050, 652);
                for (int i = 0; i < 100 && b.Local.Game.State != Phase.Playing; i++) tick();
                Check(b.Local.Game.State == Phase.Playing, "guest failed to enter game");
                Draw(canvas, guest, "guest", 1024, 576);
                guest.Escape();
                Draw(canvas, guest, "");
                Click(canvas, guest, 300, 450);
                for (int i = 0; i < 70 && a.Local.Game.State != Phase.Lobby; i++) tick();
                Check(a.Local.Game.State == Phase.Lobby && a.Local.Game.Count() == 1, "guest exit not propagated");
                host.Escape();
                Check(host.OnHome && guest.OnHome, "cannot return to home");
            }
        }

        private static void FullLobbySwap()
        {
            using (var a = new PlaySession())
            using (var b = new PlaySession())
            using (var c = new PlaySession())
            using (var d = new PlaySession())
            using (var canvas = new WinCanvas())
            {
                var host = new DuelScreen(a, delegate { });
                var guest = new DuelScreen(b, delegate { });
                var clients = new[] { a, b, c, d };
                Action<Func<bool>, string> wait = delegate(Func<bool> condition, string label)
                {
                    for (int i = 0; i < 100 && !condition(); i++)
                    {
                        foreach (PlaySession client in clients) client.Pump(0.05, Idle, Idle);
                        Thread.Sleep(2);
                    }
                    Check(condition(), label);
                };
                Check(a.Local.Host("房主", 0, true), "four-player host");
                a.Local.Choose(Side.Angel);
                for (int i = 1; i < clients.Length; i++)
                {
                    Room peer = clients[i].Local;
                    Check(peer.Join("来客" + i, "127.0.0.1", a.Local.Port), "four-player join");
                    wait(() => peer.Me != null, "seat not assigned");
                    peer.Choose(i == 2 ? Side.Angel : Side.Demon);
                    peer.SetReady(true);
                }
                wait(() => b.Local.Game.Count() == 4 && b.Local.Game.StartBlock == "", "full lobby never ready");
                Draw(canvas, guest, "");
                Check(!guest.HasAction(206, 210), "cannot join a full team");
                Click(canvas, guest, 448, 210);
                wait(() => a.Local.Game.Get(2).Team == Side.None, "guest could not release a seat");
                Check(!a.Local.Game.Get(2).Ready && !a.Local.Start(), "unassigned guest stayed ready");
                Draw(canvas, host, "");
                Click(canvas, host, 448, 210);
                wait(() => b.Local.Game.Get(1).Team == Side.Demon, "host could not switch");
                Draw(canvas, guest, "");
                Click(canvas, guest, 206, 210);
                wait(() => b.Local.Me.Team == Side.Angel, "guest could not switch");
                Check(!a.Local.Start(), "swapping teams must require a new ready confirmation");
                Draw(canvas, guest, "");
                Click(canvas, guest, 1050, 652);
                wait(() => a.Local.Game.StartBlock == "", "swapped guest could not ready");
                Check(a.Local.Game.Count(Side.Angel) == 2 && a.Local.Game.Count(Side.Demon) == 2 && a.Local.Start(), "2v2 start after swap");
                wait(() => d.Local.Game.State == Phase.Playing, "fourth client did not enter");
                Draw(canvas, host, "");
            }
        }

        private static void WindowSmoke()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var window = new DreamWindow())
            {
                window.ClientSize = new Size(960, 540);
                using (var img = new Bitmap(window.Width, window.Height)) window.DrawToBitmap(img, new Rectangle(0, 0, window.Width, window.Height));
                Check(window.Controls.Count == 2, "nickname and address fields missing");
                foreach (Control field in window.Controls)
                    Check(field.Width > 100 && field.Left >= 0 && field.Right < window.ClientSize.Width, "field outside client area");
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            previews = args.Length > 0 && args[0] == "--preview";
            try
            {
                WindowSmoke();
                DuoScreens();
                NetworkScreens();
                FullLobbySwap();
                Console.WriteLine("PASS: WinForms startup, same-screen duo, 3 maps, controls, results, leave/return, full 2v2 team swap; " + checks + " assertions");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FAIL after " + checks + " checks: " + ex);
                return 1;
            }
        }
    }
}
