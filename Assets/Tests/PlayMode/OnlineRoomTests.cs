using System;
using System.IO;
using System.Threading;
using DreamNet;
using Script.Map.BlackAndWhite;
#if !DREAMNET_CHECK
using NUnit.Framework;
#endif

namespace Tests.PlayMode
{
    public sealed class OnlineRoomTests
    {
        private int checks;

        private void Check(bool condition, string step)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(step);
        }

        private sealed class Table : IDisposable
        {
            public readonly Room[] Peers;
            public Room Host { get { return Peers[0]; } }

            public Table(int count)
            {
                Peers = new Room[count];
                for (int i = 0; i < count; i++) Peers[i] = new Room(s => { }, true);
                if (!Host.Host("房主", 0, true)) throw new InvalidOperationException(Host.Error);
            }

            public void Connect()
            {
                for (int i = 1; i < Peers.Length; i++)
                {
                    Room peer = Peers[i];
                    if (!peer.Join("旅梦人" + i, "127.0.0.1", Host.Port)) throw new InvalidOperationException(peer.Error);
                    Until(() => peer.Me != null, "join player");
                }
                Until(() => All(r => r.Game != null && r.Game.Count() == Peers.Length), "sync seats");
            }

            public void Pump()
            {
                foreach (var r in Peers) r.Pump(1.0 / 60, default(Controls));
            }

            public bool All(Func<Room, bool> predicate)
            {
                foreach (var r in Peers) if (!predicate(r)) return false;
                return true;
            }

            public void Until(Func<bool> ready, string step)
            {
                for (int i = 0; i < 360; i++)
                {
                    Pump();
                    if (ready()) return;
                    Thread.Sleep(1);
                }
                string error = step;
                foreach (var room in Peers) if (room.Error != "") error += " / " + room.Error;
                throw new TimeoutException(error);
            }

            public void Prepare(Arena arena)
            {
                Host.Pick(arena);
                Until(() => All(r => r.Game.Map == arena && r.Game.State == Phase.Lobby), "map confirmed");
                foreach (var r in Peers)
                {
                    r.Choose(r.LocalId % 2 == 1 ? Side.Demon : Side.Angel);
                    if (!r.IsHost) r.SetReady(true);
                }
                Until(() => Host.Game.StartBlock.Length == 0, "lobby ready");
            }

            public void Dispose()
            {
                foreach (var peer in Peers) peer.Dispose();
            }
        }

        private static ScenePose At(float x)
        {
            return new ScenePose { X = x, Y = 1.5f, Z = -3.125f, Qy = 0.6f, Qw = 0.8f };
        }

        private static BattleFrame MakeFrame(Match match, bool full)
        {
            var frame = new BattleFrame
            {
                Round = match.Round, Map = match.Map, Remaining = 52.5f, San = 73,
                HasDreamer = match.Map == Arena.Swarm, Dreamer = At(3), StartTime = 2, StopTime = -1,
                Connected = true, Cascading = true, Hand = At(-2), Route = 1, RouteCount = 3, Filled = 7, Slots = 13, Growth = 1.23f,
                ShotsClipped = full
            };
            foreach (var p in match.Players)
            {
                if (p == null) continue;
                frame.Actors.Add(new BattleFrame.Actor
                {
                    Id = p.Id, Pose = At(-p.Id * 3f), Hp = p.Id == 1 ? 0 : 82,
                    Walking = p.Id == 2, Attacking = p.Id == 3, Cooldown = 8.5f, Feedback = 1
                });
            }
            if (match.Map == Arena.Tiles)
                for (int i = 0; i < frame.Owners.Length; i++) frame.Owners[i] = (byte)(1 + (i % 12 + i / 12) % 2);
            else if (match.Map == Arena.Domino)
            {
                for (int i = 0; i < (full ? BattleFrame.MaxPieces : 6); i++)
                    frame.Pieces.Add(new BattleFrame.Piece
                    {
                        Id = i + 1, Pose = At(i / 16f), Color = (byte)(i % 6), State = (byte)(i % 3),
                        Final = i == 0, Weight = 2, Route = i % 3, Slot = i - 1, FallX = -1, Balance = -0.25f
                    });
            }
            else
            {
                frame.Spawned = 20;
                frame.SafeTime = 0.125f;
                for (int i = 1; i <= 14; i++) frame.Bugs.Add(new BattleFrame.Visual { Id = i, Pose = At(i) });
            }
            for (int i = 0; i < (full ? BattleFrame.MaxLines : 2); i++)
                frame.Lines.Add(new BattleFrame.Visual { Id = i + 1, Pose = At(i), Time = i == 0 ? -1 : 0.5f });
            if (frame.Map == Arena.Tiles)
            {
                frame.PatternTime = 13.5f;
                frame.SkillId = 4;
                frame.SkillTime = 1.25f;
            }
            for (int i = 0; i < (full ? BattleFrame.MaxAreas : 2); i++)
                frame.Areas.Add(new BattleFrame.Area
                {
                    Id = i + 1, X = i - 2, Y = 0.05f, Z = -3, Range = SampleRange(i),
                    Duration = 1.5f, Remaining = i == 0 ? 0f : 0.65f,
                    WarningEffect = i + 42, ImpactEffect = int.MaxValue - i
                });
            for (int i = 0; i < (full ? BattleFrame.MaxBullets : 7); i++)
                frame.Bullets.Add(new BattleFrame.Visual { Id = i + 1, Model = 1, Pose = At(i % 20), Team = (byte)(i % 3) });
            return frame;
        }

        private static AreaRange SampleRange(int index)
        {
            switch (index % 5)
            {
                case 1: return AreaRange.Rectangle(1.25f, 3.5f, -53.5f);
                case 2: return AreaRange.Sector(5f, 250f, 30f);
                case 3: return AreaRange.Ring(4f, 2.5f);
                case 4: return AreaRange.Cross(2f, 8f, 45f);
                default: return AreaRange.Circle(1.75f);
            }
        }

        private void CheckFrame(Room room, bool full)
        {
            var frame = new BattleFrame();
            frame.Decode(room.SceneFrame, room.Game);
            Check(frame.Round == room.Game.Round && frame.Map == room.Game.Map, "wrong scene");
            Check(frame.Remaining == 52.5f && frame.San == 73, "timer and SAN");
            Check(frame.Actors.Count == room.Game.Count() && frame.Actors[0].Hp == 0 && frame.Actors[1].Hp == 82, "health");
            Check(frame.Actors[1].Walking && frame.Actors[1].Cooldown == 8.5f && frame.Actors[1].Feedback == 1, "member presentation");
            Check(frame.Actors[0].Pose.X == -3 && Math.Abs(frame.Actors[0].Pose.Qy - 0.6f) < 0.0001f, "world transform");
            Check(frame.Lines.Count == (full ? BattleFrame.MaxLines : 2) && frame.Lines[0].Time == -1, "timeline");
            Check(frame.Areas.Count == (full ? BattleFrame.MaxAreas : 2) && frame.Areas[0].Impact && !frame.Areas[1].Impact &&
                frame.Areas[1].Id == 2 && frame.Areas[1].X == -1 && frame.Areas[1].Y == 0.05f && frame.Areas[1].Z == -3 &&
                frame.Areas[1].Duration == 1.5f && frame.Areas[1].Remaining == 0.65f && frame.Areas[1].Radius == 1.75f &&
                frame.Areas[1].WarningEffect == 43 && frame.Areas[1].ImpactEffect == int.MaxValue - 1, "telegraphs");
            for (int i = 0; i < frame.Areas.Count; ++i)
            {
                var expected = SampleRange(i);
                Check(frame.Areas[i].Range.SameDimensions(expected) && frame.Areas[i].Range.Yaw == expected.Yaw, "range geometry");
            }
            Check(frame.Bullets.Count == (full ? BattleFrame.MaxBullets : 7) && frame.Bullets[2].Team == 2 && frame.ShotsClipped == full, "visual set");
            if (frame.Map == Arena.Tiles)
            {
                Check(frame.Owners.Length == 96, "tile count");
                Check(frame.PatternTime == 13.5f, "pattern timeline clock");
                Check(frame.SkillId == 4 && frame.SkillTime == 1.25f, "independent cast clock");
                for (int i = 0; i < frame.Owners.Length; i++) Check(frame.Owners[i] == 1 + (i % 12 + i / 12) % 2, "tile ownership");
            }
            if (frame.Map == Arena.Swarm)
            {
                Check(frame.HasDreamer && frame.StartTime == 2 && frame.StopTime == -1, "dreamer");
                Check(frame.Spawned == 20 && frame.SafeTime == 0.125f && frame.Bugs.Count == 14 && frame.Bugs[13].Id == 14, "swarm");
            }
            if (frame.Map == Arena.Domino)
            {
                Check(frame.Connected && frame.Cascading && frame.Pieces[0].Final && frame.Pieces[0].Slot == -1, "domino final");
                Check(frame.Pieces[5].State == 2 && frame.Pieces[5].Color == 5 && frame.Pieces[5].FallX == -1, "domino state");
                Check(frame.Hand.X == -2 && frame.Route == 1 && frame.Filled == 7 && frame.Slots == 13, "domino route");
                Check(frame.Pieces.Count == (full ? BattleFrame.MaxPieces : 6), "domino count");
            }
        }

        private void TileRules()
        {
            int paints = 0;
            var score = new BlackAndWhiteScore((index, side) => paints++);
            Check(SceneRules.TileCount == 96 && score.Remaining == 90 && score.CheckMission() == 0, "tile duration and size");
            for (int i = 0; i < SceneRules.TileCount; i++)
                Check(score.OwnerAt(i) == 1 + (i / 12 + i % 12) % 2, "alternating opening");
            Check(score.White == 48 && score.Black == 48 && paints == 0, "balanced opening without animation");
            Check(!score.Claim(-1, 1) && !score.Claim(96, 2, true) && !score.Claim(0, 0) && !score.Claim(1, 3), "invalid tile or team");
            score.Claim(0, 1);
            score.Claim(0, 2);
            score.Claim(95, 2);
            score.Claim(95, 1);
            score.Claim(2, 1);
            score.Advance(1);
            Check(score.Pressed(0) && score.OwnerAt(0) == 1 && paints == 0, "standing cannot paint");
            score.Claim(0, 2);
            score.Claim(0, 2);
            score.Advance(1);
            Check(!score.Pressed(95) && score.OwnerAt(95) == 1 && paints == 0, "simultaneous exit or same side");
            Check(score.Pressed(0) && score.OwnerAt(0) == 1, "second player still present");
            score.Advance(1);
            Check(!score.Pressed(0) && score.White == 47 && score.Black == 49 && paints == 1, "last demon left");
            score.Claim(0, 2);
            score.Claim(0, 1);
            score.Advance(1);
            score.Claim(0, 1);
            score.Claim(1, 1);
            score.Advance(85.75f);
            Check(score.Remaining == .25f && score.OwnerAt(0) == 2, "last angel still present");
            score.Claim(2, 2);
            score.Advance(.5f);
            Check(score.White == 49 && score.Black == 47 && score.CheckMission() == 1, "last frame win");
            Check(score.OwnerAt(2) == 1 && !score.Claim(0, 2) && !score.Claim(95, 2, true), "no forced release on timeout");
            score.Advance(1);
            Check(score.CheckMission() == 1 && paints == 3, "result changed after timeout");

            const int middle = 3 * 12 + 5;
            score = new BlackAndWhiteScore();
            score.Claim(middle, 1, true);
            score.Claim(middle + 1, 2);
            score.Advance(1);
            Check(score.White == 51 && score.OwnerAt(middle + 1) == 2 && score.OwnerAt(middle - 12) == 1,
                "cross skips occupied cells");
            score.Claim(middle, 2, true);
            score.Claim(middle, 2);
            score.Advance(89);
            Check(score.White == 44 && score.OwnerAt(middle) == 1 && score.OwnerAt(middle + 13) == 2 &&
                score.CheckMission() == 2, "nine tile reversal excludes caster");

            score = new BlackAndWhiteScore();
            score.Claim(middle, 2, true);
            score.Claim(middle, 1, true);
            score.Advance(1);
            Check(score.OwnerAt(middle) == 1 && score.OwnerAt(middle - 1) == 2 && score.White == 44, "skill conflict");
            score = new BlackAndWhiteScore();
            score.Claim(0, 1, true);
            score.Claim(95, 2, true);
            score.Advance(1);
            Check(score.White == 48 && score.Black == 48 && score.OwnerAt(11) == 2 && score.OwnerAt(84) == 2, "area wrapped across edge");
            for (int i = 0; i < SceneRules.TileCount; i++) score.Claim(i, 2);
            score.Advance(1);
            score.Advance(1);
            Check(score.Black == 96 && score.White == 0 && score.CheckMission() == 0, "all tiles must not finish early");
            for (int i = 0; i < 48; i++) score.Claim(i, 1);
            score.Advance(1);
            score.Advance(86);
            Check(score.White == 48 && score.Black == 48 && score.CheckMission() == -1, "full map draw");

            paints = 0;
            score = new BlackAndWhiteScore((index, side) => paints++);
            int ball = -1, other = -1;
            score.GroundSegment(.5, .5, .5, .5, ref ball);
            score.GroundSegment(.5, .5, .5, .5, ref other);
            Check(ball == 0 && paints == 0 && score.OwnerAt(0) == 1, "landing waits for Advance");
            score.Advance(1);
            Check(score.White == 47 && score.Black == 49 && paints == 1, "two landings merge into one turn");
            score.GroundSegment(.5, .5, .9, .5, ref ball);
            score.Advance(1);
            Check(paints == 1, "no repeat while rolling inside one tile");
            score.GroundSegment(.9, .5, 14, .5, ref ball);
            score.Advance(1);
            Check(paints == 12 && ball == -1 && score.White == 48, "large step reaches the far edge without wrapping");
            score.GroundSegment(14, .5, 10.5, .5, ref ball);
            score.Advance(1);
            Check(paints == 14 && ball == 10 && score.OwnerAt(11) == 2, "re-entry rolls visited tiles again");

            ball = -1;
            score = new BlackAndWhiteScore();
            score.GroundSegment(.5, 3.5, 2, 2, ref ball);
            score.Advance(1);
            score.GroundSegment(2, 2, 3.5, .5, ref ball);
            score.Advance(1);
            Check(ball == 3 && score.White == 52 && score.OwnerAt(26) == 1 && score.OwnerAt(13) == 1,
                "split diagonal visits only four tiles, not neighbours touching a corner");
            score.GroundSegment(3.5, .5, .5, 3.5, ref ball);
            score.Advance(1);
            Check(score.White == 49 && score.OwnerAt(3) == 1 && ball == 36, "reverse skips starting tile");

            score = new BlackAndWhiteScore();
            ball = -1;
            score.Claim(0, 1);
            score.Claim(1, 1);
            score.Claim(1, 2);
            score.Claim(2, 2);
            score.GroundSegment(.5, .5, 2.5, .5, ref ball);
            score.Advance(1);
            Check(score.White == 48 && score.OwnerAt(2) == 1, "standing blocks rolls");
            other = -1;
            score.GroundSegment(.5, .5, 3.5, .5, ref other);
            score.Claim(middle, 1, true);
            score.Claim(middle, 2, true);
            score.GroundSegment(3.5, 3.5, 5.5, 3.5, ref ball);
            score.Advance(1);
            Check(score.OwnerAt(0) == 1 && score.OwnerAt(1) == 2 && score.OwnerAt(2) == 2 && score.OwnerAt(3) == 1,
                "single or contested exits take precedence but free tiles flip");
            Check(score.OwnerAt(middle - 2) == 1 && score.OwnerAt(middle - 1) == 2 && score.OwnerAt(middle) == 1,
                "single or contested skills block rolls");
            score.Advance(88);
            Check(score.OwnerAt(0) == 1 && score.OwnerAt(1) == 2 && score.OwnerAt(middle) == 1, "vetoed rolls expire");
            score.GroundSegment(.5, .5, .5, .5, ref ball);
            score.Advance(1);
            Check(score.OwnerAt(0) == 1, "no rolling after timeout");

            ball = -1;
            score = new BlackAndWhiteScore();
            score.GroundSegment(.5, .5, 1.5, 1.50001, ref ball);
            score.Advance(90);
            Check(score.OwnerAt(12) == 1 && score.OwnerAt(1) == 2 && score.Black == 49 && score.CheckMission() == 2,
                "a near-corner crossing includes even a very short visit on the final tick");
        }

        private void SpawnAssignments()
        {
            int layouts = 0;
            for (int count = 2; count <= 4; count++)
            for (int mask = 0; mask < (1 << count); mask++)
            {
                var match = new Match();
                var seats = new Runner[count];
                int angels = 0;
                for (int i = 0; i < count; i++)
                {
                    int id = match.Add("P" + (i + 1));
                    Side side = (mask & (1 << i)) == 0 ? Side.Angel : Side.Demon;
                    if (side == Side.Angel) angels++;
                    match.Choose(id, side);
                    match.Ready(id, true);
                    seats[i] = match.Get(id);
                }
                int demons = count - angels;
                bool valid = angels >= 1 && angels <= 2 && demons >= 1 && demons <= 2;
                Check((match.StartBlock == "") == valid, "invalid team composition accepted or valid seats rejected");
                Check(match.Count(Side.Angel) <= 2 && match.Count(Side.Demon) <= 2, "third team member accepted");
                if (!valid) continue;
                foreach (Arena map in new[] { Arena.Tiles, Arena.Domino, Arena.Swarm })
                {
                    var xs = new float[count];
                    var zs = new float[count];
                    for (int i = 0; i < count; i++)
                    {
                        SceneRules.Spawn(map, seats, i, out xs[i], out zs[i]);
                        float x = xs[i], z = zs[i];
                        bool angel = seats[i].Team == Side.Angel;
                        if (map == Arena.Tiles)
                            Check(x > -12 && x < 12 && z > -6 && z < 10 && (x + 11) % 2 == 0 && (z + 5) % 2 == 0 && (x < 0) == angel, "tile spawn not at own cell center");
                        else if (map == Arena.Domino)
                            Check(Math.Abs(x) < 22 && Math.Abs(z) < 22 && (z < 0) == angel, "domino spawn on wrong side");
                        else
                            Check(x > -9.4f && x < 10.5f && z > -4 && z < 8.8f && (x < 0) == angel, "swarm spawn out of bounds");
                        for (int j = 0; j < i; j++)
                        {
                            float dx = x - xs[j], dz = z - zs[j];
                            Check(dx * dx + dz * dz > 0.25f, "player spawns overlap");
                        }
                    }
                    layouts++;
                }
            }
            Check(layouts == 42, "expected fourteen team orders per map");
        }

        private void RoundTrip(int count)
        {
            using (var table = new Table(count))
            {
                var host = table.Host;
                Check(!host.Start(), "one player must not start");
                table.Connect();
                Check(!host.Start(), "missing teams");
                int round = 0;
                foreach (Arena map in new[] { Arena.Tiles, Arena.Domino, Arena.Swarm })
                {
                    table.Prepare(map);
                    Check(host.Game.Get(1).Team == Side.Demon && host.Game.Get(2).Team == Side.Angel, "seat id is not team id");
                    Check(host.Start(), "could not start");
                    round++;
                    Check(host.Game.Round == round, "round number");
                    table.Until(() => table.All(r => r.Game.State == Phase.Countdown), "load signal");
                    Check(table.All(r => r.FrameSequence == 0 && r.SceneFrame == null), "stale frame between rounds");
                    for (int i = 0; i < count - 1; i++) table.Peers[i].SceneLoaded(round);
                    var last = table.Peers[count - 1];
                    last.SceneLoaded(round - 1);
                    for (int i = 0; i < 200; i++) table.Pump();
                    Check(table.All(r => r.Game.State == Phase.Countdown), "started without last player");
                    last.SceneLoaded(round);
                    table.Until(() => table.All(r => r.Game.State == Phase.Playing), "all loaded");
                    for (int i = 0; i < 30; i++) table.Pump();
                    Check(host.Game.Tick == 0 && host.Game.Remaining == 0 && host.Game.Bugs.Count == 0, "legacy board simulation ran");
                    Check(!host.Consume(2).FireHeld, "stale intent");
                    for (int i = 0; i < count; i++)
                    {
                        var request = new BattleInput
                        {
                            X = 0.25f, Z = -0.75f, HasAim = true, AimX = -18f + i, AimY = 0.25f, AimZ = -4,
                            FireHeld = true, FireTap = true, SkillHeld = true, SkillTap = true, MapTap = true
                        };
                        table.Peers[i].Submit(request);
                        request.FireTap = request.SkillTap = request.MapTap = false;
                        request.X = -0.5f;
                        request.AimZ = 8;
                        table.Peers[i].Submit(request);
                    }
                    for (int i = 0; i < 6; i++) { table.Pump(); Thread.Sleep(1); }
                    for (int i = 0; i < count; i++)
                    {
                        var value = host.Consume(i + 1);
                        Check(value.HasAim && value.AimX == -18f + i && value.AimZ == 8 && value.AimY == 0.25f, "seat aim");
                        Check(value.HasMapAim && value.MapAimX == -18f + i && value.MapAimZ == -4 && !value.MapAimIsCurrent, "map press keeps original ground hit");
                        Check(value.FireHeld && value.FireTap && value.MapTap && value.SkillHeld && value.SkillTap, "button edges");
                        Check(value.X == -0.5f && value.Z == -0.75f, "latest movement");
                        value = host.Consume(i + 1);
                        Check(!value.MapTap && !value.FireTap && !value.SkillTap && value.FireHeld, "repeated button edge");
                    }
                    if (map == Arena.Domino)
                    {
                        var press = new BattleInput
                        {
                            MapTap = true, FireTap = true, FireHeld = true, HasAim = true,
                            AimX = 7, AimZ = 8.5f, WeaponYawRadians = -1.25f
                        };
                        table.Peers[1].Submit(press);
                        for (int i = 0; i < 6; i++) { table.Pump(); Thread.Sleep(1); }
                        var shot = host.Consume(2);
                        Check(shot.MapTap && shot.FireTap && shot.HasMapAim && shot.MapAimIsCurrent &&
                            shot.WeaponYawRadians == -1.25f && shot.MapAimX == 7 && shot.MapAimZ == 8.5f && shot.MapAimY == 0,
                            "simultaneous fire and placement keep separate aims");
                        shot = host.Consume(2);
                        Check(!shot.MapTap && !shot.FireTap && !shot.HasMapAim && shot.FireHeld &&
                            shot.WeaponYawRadians == -1.25f && shot.MapAimIsCurrent, "held fire retains yaw without replaying Q");
                        table.Peers[1].Submit(press);
                        table.Peers[1].Submit(new BattleInput { X = .5f, HasAim = true, AimZ = 42, AimY = 300 });
                        for (int i = 0; i < 6; i++) { table.Pump(); Thread.Sleep(1); }
                        shot = host.Consume(2);
                        Check(shot.MapTap && shot.FireTap && shot.HasMapAim && shot.MapAimZ == 8.5f &&
                            !shot.MapAimIsCurrent && !shot.WeaponYawRadians.HasValue && shot.AimZ == 42 && shot.AimY == 300,
                            "later weapon aim replaces yaw but preserves Q position");
                    }
                    for (int i = 0; i < 30; i++) table.Pump();
                    Check(!host.Consume(2).FireHeld && host.Consume(2).X == 0, "stale input must expire");
                    bool full = count == 4 && map == Arena.Domino;
                    var bytes = MakeFrame(host.Game, full).Encode();
                    Check(bytes.Length <= Room.FrameLimit && (!full || bytes.Length > 50000), "frame size");
#if !DREAMNET_CHECK
                    if (full) UnityEngine.Debug.Log($"Full battle frame: {bytes.Length}/{Room.FrameLimit} bytes");
#endif
                    host.SetSceneFrame(round - 1, bytes);
                    Check(host.FrameSequence == 0, "accepted stale scene");
                    host.SetSceneFrame(round, bytes);
                    table.Until(() => table.All(r => r.FrameSequence == 1), "scene data");
                    for (int i = 1; i < count; i++) CheckFrame(table.Peers[i], full);
                    Side winner = map == Arena.Tiles ? Side.None : map == Arena.Domino ? Side.Angel : Side.Demon;
                    last.FinishScene(round, Side.Angel);
                    host.FinishScene(round - 1, Side.Angel);
                    Check(host.Game.State == Phase.Playing, "unauthorized result");
                    host.FinishScene(round, winner);
                    table.Until(() => table.All(r => r.Game.State == Phase.Result && r.Game.Winner == winner), "result");
                    Check(last.SceneFrame != null && last.FrameSequence == 1, "last scene lost");
                    host.Rematch();
                    table.Until(() => table.All(r => r.Game.State == Phase.Lobby), "back to lobby");
                    Check(table.All(r => !r.Me.Ready && r.SceneFrame == null), "ready state leaked between rounds");
                }
            }
        }

        private void Loadouts()
        {
            using (var table = new Table(4))
            {
                table.Connect();
                table.Prepare(Arena.Tiles);
                var host = table.Host;
                var second = table.Peers[1];
                var fourth = table.Peers[3];
                table.Until(() => table.All(r => r.Game.StartBlock == ""), "all ready before choices");
                Check(table.All(r => r.Me.CharacterId == 1 && r.Me.WeaponId == 2), "default choices");
                Check(!host.SelectLoadout(0, 1) && !host.SelectLoadout(99, 1) && !fourth.SelectLoadout(1, 200), "invalid selection");
                Check(!fourth.SelectLoadout(SceneRules.GaleId, 2) && !host.Game.SelectLoadout(4, SceneRules.GaleId, 2), "angels cannot choose Gale");
                var third = table.Peers[2];
                Check(third.SelectLoadout(SceneRules.GaleId, 2) && third.SelectionPending, "demon requests Gale");
                table.Until(() => table.All(r => !r.SelectionPending && r.Game.Get(3).CharacterId == SceneRules.GaleId && !r.Game.Get(3).Ready), "Gale confirmed on all seats");
                host.Game.Choose(3, Side.Angel);
                Check(host.Game.Get(3).Team == Side.Demon && host.Game.Get(3).CharacterId == SceneRules.GaleId, "full team preserves Gale");
                third.SetReady(true);
                table.Until(() => table.All(r => r.Game.StartBlock == ""), "ready again with Gale");
                Check(host.Game.Get(4).Ready && fourth.SelectLoadout(1, 2) && !fourth.SelectionPending, "unchanged selection keeps ready");
                Check(host.SelectLoadout(1, 1) && second.SelectLoadout(1, 3) && fourth.SelectLoadout(1, 4), "independent selections");
                Check(fourth.SelectionPending && !fourth.SelectLoadout(1, 2), "no overwrite before confirmation");
                fourth.SetReady(true);
                table.Until(() => table.All(r => !r.SelectionPending && r.Game.Get(1).WeaponId == 1 && r.Game.Get(2).WeaponId == 3 &&
                    r.Game.Get(3).WeaponId == 2 && r.Game.Get(4).WeaponId == 4), "all clients see all choices");
                Check(!host.Game.Get(2).Ready && host.Game.Get(3).Ready && !host.Game.Get(4).Ready && !host.Start(), "only edited seats lose ready");
                second.Leave();
                table.Until(() => host.Game.Get(2) == null && fourth.Game.Get(2) == null, "loadout seat gap");
                fourth.SetReady(true);
                table.Until(() => host.Game.StartBlock == "", "ready after changing options");
                Check(host.Start(), "start with sparse loadouts");
                int round = host.Game.Round;
                table.Until(() => fourth.Game.State == Phase.Countdown, "sparse loadouts arrive");
                Check(!host.SelectLoadout(1, 4) && !fourth.SelectLoadout(1, 2) && !host.Game.SelectLoadout(3, 1, 1), "round freezes choices");
                foreach (Room peer in table.Peers) peer.SceneLoaded(round);
                table.Until(() => fourth.Game.State == Phase.Playing, "start with chosen options");
                Check(fourth.Me.WeaponId == 4 && fourth.Game.Get(3).WeaponId == 2, "empty seat does not renumber choices");
                host.SetSceneFrame(round, MakeFrame(host.Game, false).Encode());
                host.FinishScene(round, Side.None);
                host.Rematch();
                table.Until(() => fourth.Game.State == Phase.Lobby && fourth.Game.Round == round, "back with choices");
                Check(fourth.Me.WeaponId == 4 && !fourth.Me.Ready && host.Me.WeaponId == 1, "rematch preserves choices");
                Check(second.Join("新玩家", "127.0.0.1", host.Port), "rejoin slot");
                table.Until(() => table.All(r => r.Game != null && r.Game.Count() == 4), "replace player");
                Check(second.LocalId == 2 && second.Me.WeaponId == 2 && !second.Me.Ready && fourth.Me.WeaponId == 4, "new player does not inherit choices");
                Check(!second.SelectLoadout(SceneRules.GaleId, 2), "unassigned player cannot choose Gale");
                Check(table.All(r => r.Game.Get(3).CharacterId == SceneRules.GaleId), "Gale survives rematch");
                third.Choose(Side.Angel);
                table.Until(() => table.All(r => r.Game.Get(3).Team == Side.Angel && r.Game.Get(3).CharacterId == SceneRules.LightId), "switching to angel resets Gale");
                third.Choose(Side.Demon);
                table.Until(() => third.Me.Team == Side.Demon, "switch back to demon");
                Check(third.SelectLoadout(SceneRules.GaleId, 2), "choose Gale again");
                table.Until(() => table.All(r => !r.SelectionPending && r.Game.Get(3).CharacterId == SceneRules.GaleId), "new choice confirmed");
                third.Leave();
                table.Until(() => host.Game.Get(3) == null && fourth.Game.Get(3) == null, "Gale seat empty");
                Check(third.Join("替补", "127.0.0.1", host.Port), "replace Gale seat");
                table.Until(() => table.All(r => r.Game != null && r.Game.Get(3)?.CharacterId == SceneRules.LightId), "replacement does not inherit Gale");
            }
        }

        private void FastReturn()
        {
            using (var table = new Table(4))
            {
                table.Connect();
                var host = table.Host;
                var client = table.Peers[3];
                var maps = new[] { Arena.Tiles, Arena.Domino, Arena.Swarm };
                for (int i = 0; i < maps.Length; i++)
                {
                    Arena map = maps[i], next = maps[(i + 1) % maps.Length];
                    Side winner = map == Arena.Tiles ? Side.None : map == Arena.Domino ? Side.Angel : Side.Demon;
                    table.Prepare(map);
                    Check(host.Start(), "start fast return");
                    int round = host.Game.Round;
                    table.Until(() => table.All(r => r.Game.State == Phase.Countdown), "fast return load");
                    Check(table.All(r => !r.ReceivedWinner(round, map).HasValue), "stale winner before load");
                    if (i > 0) Check(table.All(r => !r.ReceivedWinner(round, maps[i - 1]).HasValue), "previous winner reused for new round");
                    foreach (var peer in table.Peers) peer.SceneLoaded(round);
                    table.Until(() => table.All(r => r.Game.State == Phase.Playing), "fast return play");
                    host.SetSceneFrame(round, MakeFrame(host.Game, map == Arena.Domino).Encode());
                    host.FinishScene(round, winner);
                    host.Rematch();
                    host.Pick(next);
                    table.Until(() => table.All(r => r.Game.State == Phase.Lobby && r.Game.Map == next), "immediate rematch and map change");
                    Check(table.All(r => r.SceneFrame == null && r.FrameSequence == 0 && !r.Me.Ready), "scene leaked into lobby");
                    for (int seat = 1; seat < table.Peers.Length; seat++)
                    {
                        var guest = table.Peers[seat];
                        Check(guest.ReceivedWinner(round, map) == winner, "final result was replaced by lobby");
                        RoundStats stats = guest.ReceivedStats(round, map);
                        Check(stats != null && guest.ReceivedStats(round, next) == null && guest.ReceivedStats(round - 1, map) == null,
                            "last round stats must match the original map and round");
                        if (map == Arena.Tiles) Check(stats.White == 48 && stats.Black == 48, "final claim totals");
                        if (map == Arena.Swarm) Check(stats.Bugs == 14 && stats.SafeTime == 0.125f, "final swarm totals");
                        if (map == Arena.Domino) Check(stats.Connected && stats.Filled == 7 && stats.Slots == 13 && stats.FinalState == 0,
                            "final route and end piece");
                        Check(!guest.ReceivedWinner(round, next).HasValue && !guest.ReceivedWinner(round - 1, map).HasValue, "wrong map or round accepted");
                    }
                    client.Leave();
                    Check(!client.ReceivedWinner(round, map).HasValue, "winner retained after leave");
                    table.Until(() => host.Game.Count() == 3, "free returning seat");
                    Check(client.Join("重新加入", "127.0.0.1", host.Port), "reconnect after result");
                    table.Until(() => table.All(r => r.Game != null && r.Game.Count() == 4), "restore fourth seat");
                    Check(!client.ReceivedWinner(round, map).HasValue, "new connection inherited old result");
                    Check(table.Peers[1].ReceivedWinner(round, map) == winner, "lobby updates erased result");
                }
                table.Prepare(Arena.Swarm);
                Check(host.Start(), "load after quick rematch");
                table.Until(() => table.All(r => r.Game.State == Phase.Countdown), "load before cancel");
                host.CancelScene("取消本局");
                table.Until(() => table.All(r => r.Game.State == Phase.Lobby), "cancel after rematch");
                Check(table.All(r => !r.ReceivedWinner(host.Game.Round, Arena.Swarm).HasValue), "cancellation reported as a draw");
            }
        }

        private void Cancellation()
        {
            using (var table = new Table(4))
            using (var extra = new Room(s => { }, true))
            {
                table.Connect();
                Check(extra.Join("第五位", "127.0.0.1", table.Host.Port), "connect fifth");
                table.Until(() => { extra.Pump(0.02, default(Controls)); return !extra.Connecting; }, "full room response");
                Check(extra.Game == null && extra.Error.Contains("满"), "fifth player was not rejected");
                table.Prepare(Arena.Swarm);
                var host = table.Host;
                host.Pick(Arena.Domino);
                Check(!host.Start(), "map change must invalidate readiness");
                table.Prepare(Arena.Domino);
                Check(host.Start(), "start load cancellation");
                table.Until(() => table.All(r => r.Game.State == Phase.Countdown), "loading");
                table.Peers[1].Leave();
                table.Until(() => host.Game.State == Phase.Lobby && table.Peers[3].Game.State == Phase.Lobby, "load disconnect");
                Check(host.Game.Count() == 3 && host.Game.Get(2) == null && host.Game.Get(4) != null, "seat gap");
                table.Peers[2].SetReady(true);
                table.Peers[3].SetReady(true);
                table.Until(() => host.Game.StartBlock == "", "prepare without P2");
                Check(host.Start(), "restart with P1 P3 P4");
                table.Until(() => table.Peers[3].Game.State == Phase.Countdown && table.Peers[2].Game.State == Phase.Countdown, "sparse load");
                foreach (var r in table.Peers) r.SceneLoaded(host.Game.Round);
                table.Until(() => table.Peers[3].Game.State == Phase.Playing, "sparse start");
                table.Peers[2].Leave();
                table.Until(() => host.Game.State == Phase.Lobby && table.Peers[3].Game.State == Phase.Lobby, "play disconnect");
                Check(host.Game.Count() == 2 && !host.Game.Get(4).Ready, "cancel returned to wrong room");
                host.Leave();
                table.Until(() => table.Peers[3].Game == null, "host disconnect");
                Check(table.Peers[3].Error.Length > 0, "disconnect reason");
            }
        }

#if UNITY_EDITOR || DREAMNET_CHECK
        private sealed class LobbyCanvas : DuelCanvas
        {
            public override void Box(float x, float y, float width, float height, int color, float radius) { }
            public override void Text(string value, float x, float y, float width, float height, int size, int color, bool bold, int align) { }
            public override string Field(bool isAddress, string value, int x, int y, int width, int height) { return value; }
            public override void Stage(Match match, int localId, bool duo) { throw new InvalidOperationException("legacy board rendered"); }

            public void Click(DuelScreen screen, int x, int y)
            {
                screen.Draw(this, "主菜单");
                if (!screen.HasAction(x, y)) throw new InvalidOperationException("inactive lobby button: " + x + "," + y);
                screen.Click(x, y);
            }
        }

        private static void WaitForPair(PlaySession session, Func<bool> ready, string step)
        {
            for (int i = 0; i < 360; i++)
            {
                session.Pump(1.0 / 60, default(Controls), default(Controls));
                if (session.Error.Length > 0) throw new InvalidOperationException(step + ": " + session.Error);
                if (ready()) return;
                Thread.Sleep(1);
            }
            throw new TimeoutException(step);
        }

        private void LocalWindows()
        {
            using (var left = new PlaySession(null, true))
            using (var right = new PlaySession(null, true))
            {
                var host = left.Local;
                var guest = right.Local;
                Check(!left.OpenLocalWindow("左窗", -1) && !right.OpenLocalWindow("右窗", 65536), "invalid port");
                Check(left.OpenLocalWindow("左窗", 0) && host.IsHost && host.Port > 0, "left window creates room");
                Check(host.Address == "127.0.0.1" && right.OpenLocalWindow("右窗", host.Port), "right window joins loopback");
                Action pumpRight = () => right.Pump(1.0 / 60, default(Controls), default(Controls));
                WaitForPair(left, () =>
                {
                    pumpRight();
                    return guest.Game != null && host.Game.Count() == 2;
                }, "local window handshake");
                Check(left.LocalWindow && right.LocalWindow && !left.Duo && !right.Duo && !left.Practicing && !right.Practicing,
                    "independent windows are not practice or legacy duo");
                Check(host.LocalId == 1 && guest.LocalId == 2 && !guest.IsHost, "two distinct players");
                Check(!left.OpenLocalWindow("重复", 0) && !right.OpenLocalWindow("重复", host.Port), "no duplicate launch");
                var canvas = new LobbyCanvas();
                var leftScreen = new DuelScreen(left, () => { });
                var rightScreen = new DuelScreen(right, () => { });
                canvas.Click(leftScreen, 450, 205);
                canvas.Click(leftScreen, 1118, 215);
                WaitForPair(left, () => { pumpRight(); return guest.Game.Map == Arena.Tiles; }, "local window map");
                Check(guest.Me.Team == Side.None && !guest.Me.Ready && !host.Start(), "no auto team or ready");
                canvas.Click(rightScreen, 180, 205);
                WaitForPair(left, () => { pumpRight(); return guest.Me.Team == Side.Angel; }, "local window team");
                Check(host.Me.Team == Side.Demon && !host.Start(), "right must ready");
                canvas.Click(rightScreen, 1020, 652);
                WaitForPair(left, () => { pumpRight(); return host.Game.StartBlock == ""; }, "local window ready");
                canvas.Click(leftScreen, 1020, 652);
                WaitForPair(left, () => { pumpRight(); return guest.Game.State == Phase.Countdown; }, "local window start");
                Check(host.SceneBattle && guest.SceneBattle && host.SceneFrame == null, "both windows await original scene");
                left.Leave();
                right.Leave();
                Check(!left.LocalWindow && !right.LocalWindow && leftScreen.OnHome && rightScreen.OnHome, "leave without reconnect");
            }
        }

        private void PracticeRounds()
        {
            using (var session = new PlaySession(null, true))
            {
                var host = session.Local;
                var screen = new DuelScreen(session, () => { });
                var canvas = new LobbyCanvas();
                canvas.Click(screen, 930, 520);
                Check(session.Practicing && !session.Duo && host.SceneBattle && host.IsHost, "editor practice entry");
                WaitForPair(session, () => host.Game.Count() == 2, "practice join");
                Check(host.Me.Team == Side.None && !host.Start(), "practice requires a team");
                foreach (Arena map in new[] { Arena.Tiles, Arena.Domino, Arena.Swarm })
                {
                    Side team = map == Arena.Domino ? Side.Angel : Side.Demon;
                    canvas.Click(screen, 750 + 184 * (int)map, 215);
                    canvas.Click(screen, team == Side.Angel ? 180 : 450, 205);
                    WaitForPair(session, () => host.Game.StartBlock == "", "practice ready");
                    Check(host.Game.Map == map && host.Me.Team == team, "practice lobby selection");
                    Check(host.Game.Get(2).Team != team && host.Game.Get(2).Ready, "practice opposite side");
                    canvas.Click(screen, 1020, 652);
                    screen.Draw(canvas, "主菜单");
                    for (int i = 0; i < 16; i++) session.Pump(1.0 / 60, default(Controls), default(Controls));
                    Check(host.Game.State == Phase.Countdown && host.SceneFrame == null, "practice must wait for Unity");
                    int round = host.Game.Round;
                    host.SceneLoaded(round);
                    WaitForPair(session, () => host.Game.State == Phase.Playing, "practice handshake");
                    Check(host.Game.Tick == 0 && !host.Consume(2).HasAim, "practice ran before first frame");
                    var frame = MakeFrame(host.Game, false);
                    var actor = frame.Actors[1];
                    actor.Cooldown = 0;
                    frame.Actors[1] = actor;
                    host.SetSceneFrame(round, frame.Encode());
                    var intent = default(BattleInput);
                    WaitForPair(session, () => { intent = host.Consume(2); return intent.HasAim; }, "practice scene input");
                    Check(intent.MapTap && (intent.X != 0 || intent.Z != 0), "practice movement and ability");
                    Check(!host.Consume(2).MapTap && !host.Consume(1).HasAim, "practice input isolation");
                    host.FinishScene(round, team);
                    screen.Draw(canvas, "主菜单");
                    session.Pump(0.1, default(Controls), default(Controls));
                    Check(host.Game.State == Phase.Result, "practice must wait for return button");
                    host.Rematch();
                    WaitForPair(session, () => host.Game.StartBlock == "", "practice rematch");
                    Check(host.Game.State == Phase.Lobby && host.SceneFrame == null, "practice reset");
                }
                canvas.Click(screen, 1160, 50);
                Check(screen.OnHome && !session.Practicing && host.Game == null, "practice leave");
                canvas.Click(screen, 930, 520);
                WaitForPair(session, () => host.Game.Count() == 2, "reopen practice");
                host.Leave();
                session.Pump(0.02, default(Controls), default(Controls));
                Check(screen.OnHome && !session.Practicing && session.Error.Length > 0, "practice disconnected");
            }
        }
#endif

#if DREAMNET_CHECK
        public static int Main()
        {
            var test = new OnlineRoomTests();
            try
            {
                test.TileRules();
                Console.WriteLine("PASS: tile ownership, contested abilities, last-frame scoring and draw");
                test.SpawnAssignments();
                Console.WriteLine("PASS: 42 spawn layouts and team limits");
                for (int count = 2; count <= 4; count++)
                {
                    test.RoundTrip(count);
                    Console.WriteLine("PASS: {0} players, 3 rounds", count);
                }
                test.Cancellation();
                Console.WriteLine("PASS: lobby, load, disconnect, sparse seats");
                test.Loadouts();
                Console.WriteLine("PASS: per-seat selection, changes, sparse seats, rematch and replacement");
                test.FastReturn();
                Console.WriteLine("PASS: immediate rematch, map switch, reconnect and cancellation");
                test.LocalWindows();
                Console.WriteLine("PASS: local windows join and choose independently");
                test.PracticeRounds();
                Console.WriteLine("PASS: practice lobby, original scene protocol, 3 rounds; {0} total checks", test.checks);
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }
#else
        [Test]
        public void OriginalTilesResolveClaimsAndTimeLimit() { TileRules(); }

        [Test]
        public void OriginalMapsSpawnEveryTeamOrder() { SpawnAssignments(); }

        [TestCase(2), TestCase(3), TestCase(4)]
        public void SceneRoomRounds(int count) { RoundTrip(count); }

        [Test]
        public void DisconnectAndRejoinSparseRoom() { Cancellation(); }

        [Test]
        public void SeatSelectionsSurviveRematch() { Loadouts(); }

        [Test]
        public void ImmediateRematchPreservesSceneResult() { FastReturn(); }

#if UNITY_EDITOR
        [Test]
        public void LocalWindowsJoinAndChooseIndependently() { LocalWindows(); }

        [Test]
        public void EditorPracticeRoundTripsThroughLobby() { PracticeRounds(); }
#endif
#endif
    }
}
