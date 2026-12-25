using System;

namespace DreamNet
{
    public enum Arena : byte { Domino, Swarm, Tiles }
    public enum Side : byte { None, Angel, Demon }
    public enum Phase : byte { Lobby, Countdown, Playing, Result }
    public enum CardKind : byte { Planned, Gap, Normal, Gold }

    public struct Point
    {
        public readonly float X;
        public readonly float Z;

        public Point(float x, float z)
        {
            X = x;
            Z = z;
        }

        public float DistanceSquared(float x, float z)
        {
            return (X - x) * (X - x) + (Z - z) * (Z - z);
        }
    }

    public struct Block
    {
        public readonly float X, Z, Width, Depth;

        public Block(float x, float z, float width, float depth)
        {
            X = x;
            Z = z;
            Width = width;
            Depth = depth;
        }

        public bool Touches(float x, float z, float radius)
        {
            return Math.Abs(x - X) < Width * 0.5f + radius && Math.Abs(z - Z) < Depth * 0.5f + radius;
        }
    }

    public static class Board
    {
        public const int Width = 24, Depth = 16, Columns = 12, Rows = 8;
        public const int Lanes = 3, Length = 11, CardCount = Lanes * Length;
        public const int Quota = 20, Limit = 15, ClearSeconds = 10;
        public const float Body = 0.46f, CardReach = 2.45f, StartReach = 2.6f, BugReach = 3.25f;
        public static readonly Point Start = new Point(1.55f, 8);
        public static readonly Point Finish = new Point(22.45f, 8);
        public static readonly Point[] Nests = { new Point(3, 13), new Point(21, 3), new Point(12, 8), new Point(3, 3), new Point(21, 13) };
        public static readonly Block[] Blocks =
        {
            new Block(7.3f, 5, 3.4f, 1.3f), new Block(16.7f, 11, 3.4f, 1.3f),
            new Block(7.3f, 11, 1.3f, 3.5f), new Block(16.7f, 5, 1.3f, 3.5f)
        };

        public static int Duration(Arena map)
        {
            return map == Arena.Tiles ? 75 : 90;
        }

        public static int Cell(float x, float z)
        {
            return Math.Max(0, Math.Min(Columns - 1, (int)(x / 2))) + Columns * Math.Max(0, Math.Min(Rows - 1, (int)(z / 2)));
        }

        public static Point Tile(int index)
        {
            return new Point(1 + 2 * (index % Columns), 1 + 2 * (index / Columns));
        }

        public static bool InStamp(Side side, int origin, int index)
        {
            int x = Math.Abs(index % Columns - origin % Columns);
            int z = Math.Abs(index / Columns - origin / Columns);
            return side == Side.Angel ? (x == 0 && z <= 2) || (z == 0 && x <= 2) : x <= 1 && z <= 1;
        }

        public static Point Slot(int index)
        {
            int lane = index / Length;
            int step = index % Length;
            float t = (step + 1f) / (Length + 1);
            float curve = (float)Math.Sin(t * Math.PI);
            float offset = lane == 1 ? (float)Math.Sin(2 * Math.PI * t) * 0.55f : (lane - 1) * (1.6f + 3.45f * curve);
            return new Point(Start.X + t * (Finish.X - Start.X), 8 + offset);
        }

        public static bool Missing(int index)
        {
            int lane = index / Length;
            int step = index % Length;
            return step == 2 + lane || step == 8 - lane;
        }

        public static bool Walkable(Arena map, float x, float z, float radius)
        {
            if (x < radius || z < radius || x > Width - radius || z > Depth - radius) return false;
            if (map != Arena.Swarm) return true;
            for (int i = 0; i < Blocks.Length; i++)
                if (Blocks[i].Touches(x, z, radius)) return false;
            return true;
        }
    }

    public struct Controls
    {
        public int X, Z;
        public bool Skill, Launch;

        public Controls(int x, int z, bool skill, bool launch)
        {
            X = Math.Sign(x);
            Z = Math.Sign(z);
            Skill = skill;
            Launch = launch;
        }
    }

    public sealed class Runner
    {
        public byte Id;
        public string Name = "";
        public Side Team;
        public bool Ready;
        public int CharacterId = 1, WeaponId = 2;
        public float X, Z, CastX, CastZ;
        public int Cooldown, Pulse, HintTime;
        public string Hint = "";
        internal int LastCell = -1, Silence;
        internal Controls Input;

        public void Tell(string message)
        {
            Hint = message;
            HintTime = Match.Rate * 2;
        }

        internal void Move(Arena map, float speed)
        {
            if (Cooldown > 0) Cooldown--;
            if (Pulse > 0) Pulse--;
            if (HintTime > 0) HintTime--;
            if (++Silence > Match.Rate / 2) Input = new Controls();
            float step = speed / Match.Rate;
            if (Input.X != 0 && Input.Z != 0) step *= 0.70710678f;
            float nx = X + Input.X * step;
            float nz = Z + Input.Z * step;
            if (Board.Walkable(map, nx, Z, Board.Body)) X = nx;
            if (Board.Walkable(map, X, nz, Board.Body)) Z = nz;
        }
    }

    public struct Card
    {
        public CardKind Kind;
        public int Shield;
        public bool Down;
    }

    public sealed class Bug
    {
        public int Id;
        public float X, Z;
        internal float Dx, Dz;
    }
}
