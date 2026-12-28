using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using DreamNet;

namespace DreamOnlineWin.Tests
{
    internal static class NetChecks
    {
        private static int checks;
        private static int groups;

        private static void Verify(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }

        private static void Run(string label, Action action)
        {
            action();
            groups++;
            Console.WriteLine("PASS " + label);
        }

        private static void Steps(Match game, int count)
        {
            for (int i = 0; i < count; i++) game.Step();
        }

        private static Match NewMatch(Arena map)
        {
            var m = new Match();
            m.Pick(map);
            m.Add("angel");
            m.Add("demon");
            m.Choose(1, Side.Angel);
            m.Choose(2, Side.Demon);
            m.Ready(2, true);
            Verify(m.Begin(), "match should start");
            Verify(m.State == Phase.Countdown, "start without countdown");
            Steps(m, 3 * Match.Rate);
            Verify(m.State == Phase.Playing && m.Remaining == Board.Duration(map) * Match.Rate, "countdown consumed game time");
            return m;
        }

        private static void Skill(Match m, int id, Point point)
        {
            Runner p = m.Get(id);
            p.X = point.X;
            p.Z = point.Z;
            m.Control(id, m.Round, new Controls(0, 0, true, false));
            m.Step();
        }

        private static void Launch(Match m, int id)
        {
            m.Get(id).X = Board.Start.X;
            m.Get(id).Z = Board.Start.Z;
            m.Control(id, m.Round, new Controls(0, 0, false, true));
            m.Step();
        }

        private static byte[] Encoded(Match m)
        {
            return Peer.Frame(Packet.State, w => Snapshot.Write(w, m));
        }

        private static void Compare(Match a, Match b)
        {
            Verify(Convert.ToBase64String(Encoded(a)) == Convert.ToBase64String(Encoded(b)), "different authoritative snapshots");
        }

        private static void SeatRules()
        {
            Match m = new Match();
            m.Add("a!<b>天使");
            Verify(m.Get(1).Name == "ab天使", "name filtering");
            m.Choose(1, Side.Demon);
            Verify(!m.Begin(), "solo start");
            m.Add("b");
            m.Choose(2, Side.Demon);
            m.Ready(2, true);
            Verify(!m.Begin(), "same team play");
            m.Add("c");
            m.Choose(3, Side.Demon);
            Verify(m.Get(3).Team == Side.None, "third player on one team");
            m.Choose(3, Side.Angel);
            m.Ready(3, true);
            m.Pick(Arena.Domino);
            Verify(!m.Get(2).Ready && !m.Get(3).Ready && !m.Begin(), "all guests must confirm map change");
            m.Ready(2, true);
            m.Ready(3, true);
            Verify(m.Begin() && m.Add("late") == 0, "join during play");
            m.Choose(1, Side.Angel);
            Verify(m.Get(1).Team == Side.Demon, "team changed mid-game");
            m.Remove(3);
            Verify(m.State == Phase.Lobby && !m.Get(2).Ready, "disconnect not cancelled");
        }

        private static void PaintTests()
        {
            Match m = NewMatch(Arena.Tiles);
            Verify(m.White == 48 && m.Tiles.Length == 96, "starting tiles");
            Runner a = m.Get(1), d = m.Get(2);
            a.X = 5; a.Z = 7;
            d.X = 7; d.Z = 7;
            m.Step();
            Verify(m.Tiles[38] == Side.Angel && m.Tiles[39] == Side.Demon, "wrong foot colors");
            a.X = 7; d.X = 5;
            m.Step();
            Verify(m.Tiles[38] == Side.Demon && m.Tiles[39] == Side.Angel, "opponent cannot reclaim");
            a.X = d.X = 9;
            Side before = m.Tiles[40];
            m.Step();
            Verify(m.Tiles[40] == before, "simultaneous contest");
            Steps(m, 11 * Match.Rate);
            Verify(m.Tiles[38] == Side.Demon && m.Tiles[39] == Side.Angel, "tiles expired");
            for (int i = 0; i < m.Tiles.Length; i++) m.Tiles[i] = Side.Demon;
            Skill(m, 1, Board.Tile(42));
            Verify(m.White == 9 && m.Tiles[42 - 24] == Side.Angel && m.Tiles[41 - 12] == Side.Demon, "cross shape");
            int cd = a.Cooldown;
            Skill(m, 1, Board.Tile(42));
            Verify(a.Cooldown == cd - 1 && d.Cooldown == 0, "independent cooldowns");
            for (int i = 0; i < m.Tiles.Length; i++) m.Tiles[i] = Side.Angel;
            Skill(m, 2, Board.Tile(42));
            Verify(m.White == 87 && m.Tiles[41 - 12] == Side.Demon && m.Tiles[40] == Side.Angel, "square shape");
            m.Remaining = 1;
            m.Step();
            Verify(m.Winner == Side.Angel, "white majority");
            m = NewMatch(Arena.Tiles);
            m.Step();
            m.Remaining = 1;
            m.Step();
            Verify(m.Winner == Side.None && m.State == Phase.Result, "tie");
            m = NewMatch(Arena.Tiles);
            Skill(m, 2, Board.Tile(44));
            Steps(m, m.Remaining);
            Verify(m.Winner == Side.Demon, "black majority");
        }

        private static void DominoTests()
        {
            Match m = NewMatch(Arena.Domino);
            Launch(m, 2);
            Verify(m.Wave == 0, "demon must not start a chain");
            Steps(m, 12 * Match.Rate);
            Verify(m.Dealt == Board.CardCount, "dreamer did not finish");
            Launch(m, 1);
            Steps(m, 4 * Match.Rate);
            Verify(m.Wave == 0 && m.State == Phase.Playing, "broken chain must reset");
            foreach (Card c in m.Cards) Verify(!c.Down, "reset must restore all cards");
            Skill(m, 2, Board.Slot(0));
            Verify(m.Cards[0].Kind == CardKind.Gap, "demon cannot break lane");
            Skill(m, 1, Board.Slot(2));
            Verify(m.Cards[2].Kind == CardKind.Gold && m.Cards[2].Shield > 0, "angel cannot repair");
            m.Get(2).Cooldown = 0;
            Skill(m, 2, Board.Slot(2));
            Verify(m.Cards[2].Kind == CardKind.Gold, "gold shield bypass");
            m = NewMatch(Arena.Domino);
            Steps(m, 12 * Match.Rate);
            Skill(m, 1, Board.Slot(2));
            Steps(m, 3 * Match.Rate);
            Skill(m, 1, Board.Slot(8));
            Launch(m, 1);
            Steps(m, 10);
            Verify(m.Cards[0].Down && !m.Cards[9].Down && m.Winner == Side.None, "chain did not advance one by one");
            m.Remaining = 1;
            Steps(m, 4 * Match.Rate);
            Verify(m.State == Phase.Result && m.Winner == Side.Angel && m.Cards[10].Down, "complete lane must finish even at buzzer");
            m = NewMatch(Arena.Domino);
            Steps(m, m.Remaining);
            Verify(m.Winner == Side.Demon, "domino timeout");
        }

        private static void SwarmTests()
        {
            Match m = NewMatch(Arena.Swarm);
            Verify(m.Spawned == 5 && m.Bugs.Count == 5, "initial nest count");
            Bug b = m.Bugs[0];
            Skill(m, 2, new Point(b.X, b.Z));
            Verify(m.Bugs.Count == 6 && m.Spawned == 5, "splits consumed natural quota");
            Skill(m, 1, new Point(b.X, b.Z));
            Verify(m.Bugs.Count == 4, "purify range");
            Steps(m, 32 * Match.Rate);
            Verify(m.Winner == Side.Demon && m.Bugs.Count == Board.Limit, "swarm must end at 15");
            m = NewMatch(Arena.Swarm);
            m.Bugs.Clear();
            Steps(m, 2 * Match.Rate);
            Verify(m.ClearTicks == 0 && m.Bugs.Count == 1, "new spawn did not interrupt clear timer");
            while (m.Spawned < Board.Quota && m.State == Phase.Playing)
            {
                m.Bugs.Clear();
                Steps(m, 2 * Match.Rate);
            }
            Verify(m.Spawned == 20 && m.State == Phase.Playing, "natural quota");
            m.Bugs.Clear();
            Steps(m, 10 * Match.Rate - 1);
            Verify(m.Winner == Side.None && m.State == Phase.Playing, "premature angel win");
            m.Step();
            Verify(m.State == Phase.Result && m.Winner == Side.Angel, "10s clear not rewarded");
            m = NewMatch(Arena.Swarm);
            m.Remaining = 1;
            m.Step();
            Verify(m.Winner == Side.Demon, "swarm timeout");
        }

        private static void Movement()
        {
            Match m = NewMatch(Arena.Swarm);
            Runner p = m.Get(1);
            p.Z = 5;
            for (int i = 0; i < Match.Rate; i++)
            {
                m.Control(1, m.Round, new Controls(9000, 0, false, false));
                m.Step();
            }
            Verify(p.X > 4 && p.X < 5.15f && Board.Walkable(m.Map, p.X, p.Z, Board.Body), "passed through block");
            m.Control(1, m.Round, new Controls(0, 1, false, false));
            Steps(m, Match.Rate);
            float z = p.Z;
            Steps(m, Match.Rate);
            Verify(p.Z == z, "stale controls");
            m.Control(1, m.Round - 1, new Controls(1, 1, true, false));
            m.Step();
            Verify(p.Z == z && p.Cooldown == 0, "old round input");
            foreach (Arena arena in Enum.GetValues(typeof(Arena)))
            {
                m = NewMatch(arena);
                Steps(m, 60);
                byte[] data = Encoded(m);
                using (var r = new BinaryReader(new MemoryStream(data, 3, data.Length - 3))) Compare(m, Snapshot.Read(r));
            }
        }

        private static Room QuietRoom()
        {
            return new Room(delegate(string line) { if (line.Contains("Exception")) Console.WriteLine(line); });
        }

        private static void Drive(Room[] rooms, int count, Controls guest = new Controls())
        {
            for (int step = 0; step < count; step++)
            {
                for (int i = 1; i < rooms.Length; i++) rooms[i].Pump(0.05, i == 1 ? guest : new Controls());
                rooms[0].Pump(0.05, new Controls());
                for (int i = 1; i < rooms.Length; i++) rooms[i].Pump(0, new Controls());
                Thread.Sleep(1);
            }
        }

        private static void WaitFor(Room[] rooms, Func<bool> condition, string label)
        {
            for (int step = 0; step < 100 && !condition(); step++) Drive(rooms, 1);
            string report = label;
            foreach (Room room in rooms) report += " [" + room.LocalId + " " + (room.Game == null ? room.Error : room.Game.State.ToString()) + "]";
            Verify(condition(), report);
        }

        private static void Network(int count, Arena arena)
        {
            Room[] rooms = new Room[count];
            for (int i = 0; i < count; i++) rooms[i] = QuietRoom();
            Room host = rooms[0], guest = rooms[1];
            try
            {
                Verify(host.Host("host", 0, true), "loopback host");
                int port = host.Port;
                host.Choose(Side.Angel);
                host.Pick(arena);
                for (int i = 1; i < count; i++)
                {
                    Room peer = rooms[i];
                    Verify(peer.Join("p" + i, "127.0.0.1", port), "loopback connect");
                    WaitFor(rooms, () => peer.Game != null, "hello");
                    peer.Choose(i % 2 == 0 ? Side.Angel : Side.Demon);
                    peer.SetReady(true);
                }
                WaitFor(rooms, () => host.Game.StartBlock == "" && host.Game.Count() == count, "lobby ready");
                if (count == 4)
                {
                    using (Room fifth = QuietRoom())
                    {
                        fifth.Join("fifth", "127.0.0.1", port);
                        Room[] all = { host, guest, rooms[2], rooms[3], fifth };
                        WaitFor(all, () => !fifth.Connecting, "full reject");
                        Verify(fifth.Game == null && fifth.Error.Contains("已满"), "fifth client must be rejected");
                    }
                }
                Verify(host.Start(), "host start");
                WaitFor(rooms, () => guest.Game.State == Phase.Playing, "countdown");
                using (Room late = QuietRoom())
                {
                    late.Join("late", "127.0.0.1", port);
                    Room[] all = new Room[count + 1];
                    rooms.CopyTo(all, 0);
                    all[count] = late;
                    WaitFor(all, () => !late.Connecting, "late join");
                    Verify(late.Game == null && late.Error.Contains("已经开始"), "late join accepted");
                }
                float x = host.Game.Get(2).X;
                for (int i = 0; i < 8; i++)
                {
                    guest.Pump(0.05, new Controls(-1, 0, i == 0, false));
                    host.Pump(0.05, new Controls());
                    Thread.Sleep(1);
                }
                Drive(rooms, 3);
                Verify(host.Game.Get(2).X < x && host.Game.Get(1).X == 3, "guest movement ownership");
                if (arena == Arena.Tiles) Verify(host.Game.Get(2).Cooldown > 0, "skill did not reach host");
                host.Game.Remaining = 2;
                WaitFor(rooms, () => rooms[count - 1].Game.State == Phase.Result && guest.Game.State == Phase.Result, "shared result");
                Drive(rooms, 4);
                for (int i = 1; i < count; i++) Compare(host.Game, rooms[i].Game);
                host.Rematch();
                host.Pick(arena == Arena.Tiles ? Arena.Domino : Arena.Tiles);
                WaitFor(rooms, () => guest.Game.State == Phase.Lobby && guest.Game.Map == host.Game.Map, "rematch map");
                Drive(rooms, 3);
                Verify(!host.Start(), "readiness leaked across rounds");
                for (int i = 1; i < count; i++) rooms[i].SetReady(true);
                WaitFor(rooms, () => host.Game.StartBlock == "", "ready again");
                Verify(host.Start() && host.Game.Round == 2 && host.Game.Get(2).Cooldown == 0, "restart state");
                Drive(rooms, 4);
                guest.Leave();
                WaitFor(rooms, () => host.Game.State == Phase.Lobby && host.Game.Count() == count - 1, "disconnect cancels");
                host.Leave();
                if (count > 2) WaitFor(rooms, () => rooms[2].Game == null && rooms[2].Error.Length > 0, "host left");
                Verify(host.Host("again", port, true), "cannot reuse port after shutdown: " + host.Error);
            }
            finally { foreach (Room room in rooms) room.Dispose(); }
        }

        private static void Framing()
        {
            using (Room host = QuietRoom())
            using (Room peer = QuietRoom())
            using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
            {
                Verify(!peer.Join("test", "bad ip") && peer.Error.Length > 0, "invalid address");
                Verify(host.Host("host", 0, true), "host setup");
                socket.Connect(IPAddress.Loopback, host.Port);
                socket.NoDelay = true;
                byte[] hello = Peer.Frame(Packet.Hello, w => { w.Write(Peer.Version); w.Write("fragment"); });
                socket.Send(hello, 0, 1, SocketFlags.None);
                host.Pump(0.06, new Controls());
                Verify(host.Game.Count() == 1, "partial handshake accepted");
                byte[] choose = Peer.Frame(Packet.Choose, w => { w.Write(0); w.Write((byte)Side.Demon); });
                byte[] buffer = new byte[hello.Length - 1 + choose.Length];
                Array.Copy(hello, 1, buffer, 0, hello.Length - 1);
                Array.Copy(choose, 0, buffer, hello.Length - 1, choose.Length);
                socket.Send(buffer);
                WaitFor(new[] { host }, () => host.Game.Get(2) != null && host.Game.Get(2).Team == Side.Demon, "fragmented/coalesced packets");
                socket.Send(new byte[] { 255, 255 });
                WaitFor(new[] { host }, () => host.Game.Count() == 1, "oversized frame not dropped");
                Verify(host.IsHost && host.Game.Get(1).Name == "host", "malformed client took down room");
            }
        }

        public static int Main()
        {
            try
            {
                Run("seats and map readiness", SeatRules);
                Run("tiles: contact, clash, abilities, both winners and draw", PaintTests);
                Run("domino: repair, shield, break, chain and timeout", DominoTests);
                Run("swarm: quota, split, cleanse, clear and timeout", SwarmTests);
                Run("movement, stale input and wire snapshots", Movement);
                Run("TCP: fragmentation, coalescing and malformed input", Framing);
                Run("TCP: 2 seats / tiles + rematch", () => Network(2, Arena.Tiles));
                Run("TCP: 3 seats / domino + rematch", () => Network(3, Arena.Domino));
                Run("TCP: 4 seats / swarm + rematch + full", () => Network(4, Arena.Swarm));
                Console.WriteLine("PASS: " + groups + " groups, " + checks + " assertions");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FAIL after " + checks + " assertions: " + ex);
                return 1;
            }
        }
    }
}
