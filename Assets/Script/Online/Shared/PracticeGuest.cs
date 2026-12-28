#if UNITY_EDITOR || DREAMNET_CHECK
using System;

namespace DreamNet
{
    internal sealed class PracticeGuest
    {
        private readonly BattleFrame frame = new BattleFrame();
        private int round, lastSequence;
        private double elapsed, nextPress;

        public void Pump(Room guest, double delta)
        {
            Match match = guest.Game;
            if (match.State == Phase.Lobby)
            {
                round = 0;
                return;
            }
            if (match.State == Phase.Countdown && match.Round != round)
            {
                round = match.Round;
                lastSequence = 0;
                elapsed = nextPress = 0;
                guest.SceneLoaded(round);
                return;
            }
            if (match.State != Phase.Playing || guest.SceneFrame == null) return;
            elapsed += Math.Min(0.5, Math.Max(0, delta));
            if (lastSequence == guest.FrameSequence) return;
            lastSequence = guest.FrameSequence;
            frame.Decode(guest.SceneFrame, match);
            BattleFrame.Actor actor = default(BattleFrame.Actor);
            foreach (var p in frame.Actors) if (p.Id == guest.LocalId) actor = p;
            if (actor.Hp == 0) { guest.Submit(default(BattleInput)); return; }

            double x = 8 * Math.Cos(elapsed * 0.58);
            double z = 2 + 5 * Math.Sin(elapsed * 0.94);
            double aimX = 0, aimZ = 2;
            if (match.Map == Arena.Swarm && frame.Bugs.Count != 0)
            {
                var target = frame.Bugs[0].Pose;
                aimX = target.X;
                aimZ = target.Z;
                x = aimX + 2;
                z = aimZ;
            }
            else if (match.Map == Arena.Domino)
            {
                foreach (var piece in frame.Pieces)
                {
                    if (piece.Final || piece.State != 0) continue;
                    x = piece.Pose.X + 1.25;
                    z = piece.Pose.Z;
                    aimX = piece.Pose.X;
                    aimZ = piece.Pose.Z + (guest.Me.Team == Side.Angel ? 2 : 0);
                }
            }
            double dx = x - actor.Pose.X, dz = z - actor.Pose.Z;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dz * dz));
            bool press = elapsed >= nextPress;
            if (press) nextPress = elapsed + 1.5;
            guest.Submit(new BattleInput
            {
                X = (float)(dx / distance * 0.7), Z = (float)(dz / distance * 0.7),
                HasAim = true, AimX = (float)aimX, AimZ = (float)aimZ,
                FireTap = press && (match.Map != Arena.Domino || guest.Me.Team == Side.Demon),
                MapTap = press && actor.Cooldown <= 0
            });
        }
    }
}
#endif
