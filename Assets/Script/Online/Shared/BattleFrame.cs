using System;
using System.Collections.Generic;
using System.IO;

namespace DreamNet
{
    public struct ScenePose
    {
        public float X, Y, Z, Qx, Qy, Qz, Qw;

        internal void Write(BinaryWriter w)
        {
            w.Write(X); w.Write(Y); w.Write(Z);
            w.Write((short)(Qx * 32767)); w.Write((short)(Qy * 32767));
            w.Write((short)(Qz * 32767)); w.Write((short)(Qw * 32767));
        }

        internal static ScenePose Read(BinaryReader r)
        {
            var value = new ScenePose
            {
                X = BattleFrame.Number(r), Y = BattleFrame.Number(r), Z = BattleFrame.Number(r),
                Qx = r.ReadInt16() / 32767f, Qy = r.ReadInt16() / 32767f,
                Qz = r.ReadInt16() / 32767f, Qw = r.ReadInt16() / 32767f
            };
            float norm = value.Qx * value.Qx + value.Qy * value.Qy + value.Qz * value.Qz + value.Qw * value.Qw;
            if (norm < 0.99f || norm > 1.01f) throw new InvalidDataException("无效的物体朝向");
            return value;
        }
    }

    public sealed class RoundStats
    {
        public readonly int White, Black, Bugs, Filled, Slots;
        public readonly float SafeTime;
        public readonly bool Connected, Cascading;
        public readonly byte? FinalState;

        private RoundStats(int white, int black, int bugs, float safeTime, int filled, int slots, bool connected, byte? finalState = null, bool cascading = false)
        {
            White = white;
            Black = black;
            Bugs = bugs;
            SafeTime = safeTime;
            Filled = filled;
            Slots = slots;
            Connected = connected;
            Cascading = cascading;
            FinalState = finalState;
        }

        public static RoundStats Tiles(int white, int black) { return new RoundStats(white, black, 0, 0, 0, 0, false); }
        public static RoundStats Swarm(int bugs, float safeTime) { return new RoundStats(0, 0, bugs, safeTime, 0, 0, false); }
        public static RoundStats Domino(int filled, int slots, bool connected, byte? finalState, bool cascading = false)
        {
            return new RoundStats(0, 0, 0, 0, filled, slots, connected, finalState, cascading);
        }

        public static RoundStats FromFrame(BattleFrame frame)
        {
            if (frame.Map == Arena.Swarm) return Swarm(frame.Bugs.Count, frame.SafeTime);
            if (frame.Map == Arena.Domino)
            {
                byte? finalState = null;
                foreach (var piece in frame.Pieces)
                    if (piece.Final) { finalState = piece.State; break; }
                return Domino(frame.Filled, frame.Slots, frame.Connected, finalState, frame.Cascading);
            }
            int white = 0, black = 0;
            foreach (byte owner in frame.Owners)
            {
                if (owner == (byte)Side.Angel) white++;
                else if (owner == (byte)Side.Demon) black++;
            }
            return Tiles(white, black);
        }
    }

    public enum AreaShape : byte { Circle = 0, Rectangle = 1, Sector = 2, Ring = 3, Cross = 4 }

    public struct AreaRange
    {
        public readonly AreaShape Shape;
        public readonly float Yaw;
        private readonly float size, detail;

        private AreaRange(AreaShape shape, float size, float detail, float yaw)
        {
            Shape = shape;
            this.size = size;
            this.detail = detail;
            Yaw = yaw;
        }

        public static AreaRange Circle(float radius) { return new AreaRange(AreaShape.Circle, radius, 0, 0); }
        public static AreaRange Rectangle(float width, float length, float yaw) { return new AreaRange(AreaShape.Rectangle, width, length, yaw); }
        public static AreaRange Sector(float radius, float angle, float yaw) { return new AreaRange(AreaShape.Sector, radius, angle, yaw); }
        public static AreaRange Ring(float outer, float inner) { return new AreaRange(AreaShape.Ring, outer, inner, 0); }
        public static AreaRange Cross(float width, float length, float yaw) { return new AreaRange(AreaShape.Cross, width, length, yaw); }

        public bool Directional { get { return Shape == AreaShape.Rectangle || Shape == AreaShape.Sector || Shape == AreaShape.Cross; } }
        public float Width { get { return size; } }
        public float Length { get { return detail; } }
        public float Angle { get { return detail; } }
        public float InnerRadius { get { return detail; } }
        public float Radius { get { return Shape == AreaShape.Rectangle || Shape == AreaShape.Cross ? Math.Max(Width, Length) * 0.5f : size; } }

        public bool SameDimensions(AreaRange other)
        {
            return Shape == other.Shape && size == other.size && detail == other.detail;
        }

        internal bool Valid()
        {
            if (!(Radius >= 0.1f && Radius <= BattleFrame.MaxAreaRadius && Math.Abs(Yaw) <= 360f)) return false;
            switch (Shape)
            {
                case AreaShape.Circle: return detail == 0f && Yaw == 0f;
                case AreaShape.Rectangle: return Width >= 0.2f && Length >= 0.2f;
                case AreaShape.Cross: return Width >= 0.2f && Length >= Width;
                case AreaShape.Sector: return Angle >= 1f && Angle <= 360f;
                case AreaShape.Ring: return InnerRadius >= 0.05f && InnerRadius <= Radius - 0.05f && Yaw == 0f;
                default: return false;
            }
        }

        internal void Write(BinaryWriter w)
        {
            w.Write((byte)Shape); w.Write(size); w.Write(detail); w.Write(Yaw);
        }

        internal static AreaRange Read(BinaryReader r)
        {
            return new AreaRange((AreaShape)r.ReadByte(), BattleFrame.Number(r), BattleFrame.Number(r), BattleFrame.Number(r));
        }
    }

    public sealed class BattleFrame
    {
        public const int MaxPieces = 256, MaxBugs = 64, MaxLines = 64, MaxBullets = 1536, MaxAreas = 32;
        public const float MaxAreaRadius = 32f, MaxAreaDuration = 120f;

        public struct Area
        {
            public int Id;
            public float X, Y, Z, Duration, Remaining;
            public AreaRange Range;
            public float Radius
            {
                get { return Range.Radius; }
                set { Range = AreaRange.Circle(value); }
            }
            public int WarningEffect, ImpactEffect;
            public bool Impact { get { return Remaining <= 0f; } }

            internal void Validate()
            {
                if (!(Id > 0 && Math.Abs(X) <= 100000f && Math.Abs(Y) <= 100000f && Math.Abs(Z) <= 100000f &&
                      Range.Valid() && Duration >= 0.1f && Duration <= MaxAreaDuration &&
                      Remaining >= 0f && Remaining <= Duration && WarningEffect >= 0 && ImpactEffect >= 0))
                    throw new InvalidDataException("预警攻击参数无效");
            }
        }

        public struct Actor
        {
            public byte Id, Feedback;
            public int Hp;
            public float Cooldown;
            public bool Walking, Attacking;
            public ScenePose Pose;
        }

        public struct Piece
        {
            public int Id;
            public byte Color, State;
            public bool Final;
            public int Route, Slot;
            public float Weight, Balance, FallX, FallZ;
            public ScenePose Pose;
        }

        public struct Visual
        {
            public int Id, Model;
            public byte Team;
            public float Time;
            public ScenePose Pose;
        }

        public int Round;
        public Arena Map;
        public float Remaining, San;
        public bool HasDreamer;
        public ScenePose Dreamer;
        public float StartTime, StopTime, PatternTime;
        public byte SkillId;
        public float SkillTime;
        public readonly List<Actor> Actors = new List<Actor>(Match.Capacity);
        public readonly byte[] Owners = new byte[SceneRules.TileCount];
        public int Spawned;
        public float SafeTime;
        public readonly List<Visual> Bugs = new List<Visual>();
        public bool Connected, Cascading;
        public ScenePose Hand;
        public int Route, RouteCount, Filled, Slots;
        public float Growth;
        public readonly List<Piece> Pieces = new List<Piece>();
        public readonly List<Visual> Lines = new List<Visual>();
        public readonly List<Area> Areas = new List<Area>();
        public bool ShotsClipped;
        public readonly List<Visual> Bullets = new List<Visual>();
        private readonly HashSet<int> ids = new HashSet<int>();
        private readonly MemoryStream buffer = new MemoryStream(2048);

        public void ClearObjects()
        {
            Actors.Clear(); Bugs.Clear(); Pieces.Clear(); Lines.Clear(); Areas.Clear(); Bullets.Clear();
            PatternTime = SkillTime = 0f;
            SkillId = 0;
        }

        public byte[] Encode()
        {
            Count(Actors.Count, Match.Capacity);
            Count(Pieces.Count, MaxPieces);
            Count(Bugs.Count, MaxBugs);
            Count(Lines.Count, MaxLines);
            Count(Bullets.Count, MaxBullets);
            buffer.SetLength(0);
            using (var w = new BinaryWriter(buffer, System.Text.Encoding.UTF8, true))
            {
                w.Write(Round);
                w.Write((byte)Map);
                w.Write(Remaining);
                w.Write(San);
                w.Write(HasDreamer);
                if (HasDreamer)
                {
                    Dreamer.Write(w);
                    w.Write(StartTime);
                    w.Write(StopTime);
                }
                w.Write((byte)Actors.Count);
                foreach (Actor p in Actors)
                {
                    w.Write(p.Id); p.Pose.Write(w);
                    w.Write(p.Hp); w.Write(p.Cooldown); w.Write(p.Feedback);
                    w.Write(p.Walking); w.Write(p.Attacking);
                }
                if (Map == Arena.Tiles)
                {
                    if (!(PatternTime >= 0f && PatternTime <= 100000f)) throw new InvalidDataException("弹幕时间轴时刻无效");
                    w.Write(PatternTime);
                    if (SkillId > 5 || !(SkillTime >= 0f && SkillTime <= 100000f) || (SkillId == 0 && SkillTime != 0f))
                        throw new InvalidDataException("技能演出状态无效");
                    w.Write(SkillId);
                    w.Write(SkillTime);
                    for (int i = 0; i < Owners.Length; i += 4)
                        w.Write((byte)(Owners[i] | Owners[i+1] << 2 | Owners[i+2] << 4 | Owners[i+3] << 6));
                }
                else if (Map == Arena.Swarm)
                {
                    w.Write(Spawned); w.Write(SafeTime);
                    w.Write((byte)Bugs.Count);
                    foreach (Visual bug in Bugs) { w.Write(bug.Id); bug.Pose.Write(w); }
                }
                else if (Map == Arena.Domino)
                {
                    w.Write(Connected); w.Write(Cascading); Hand.Write(w);
                    w.Write(Route); w.Write(RouteCount); w.Write(Filled); w.Write(Slots); w.Write(Growth);
                    w.Write((ushort)Pieces.Count);
                    foreach (Piece p in Pieces)
                    {
                        w.Write(p.Id); p.Pose.Write(w);
                        w.Write(p.Color); w.Write(p.State); w.Write(p.Final);
                        w.Write((short)p.Route); w.Write((short)p.Slot);
                        w.Write(p.Weight); w.Write(p.Balance); w.Write(p.FallX); w.Write(p.FallZ);
                    }
                }
                else throw new InvalidDataException("地图不存在");
                w.Write((byte)Lines.Count);
                foreach (Visual line in Lines) { w.Write(line.Id); line.Pose.Write(w); w.Write(line.Time); }
                w.Write((byte)Count(Areas.Count, MaxAreas));
                ids.Clear();
                foreach (var area in Areas)
                {
                    area.Validate();
                    if (!ids.Add(area.Id)) throw new InvalidDataException("预警攻击编号重复");
                    w.Write(area.Id); w.Write(area.X); w.Write(area.Y); w.Write(area.Z);
                    area.Range.Write(w); w.Write(area.Duration); w.Write(area.Remaining);
                    w.Write(area.WarningEffect); w.Write(area.ImpactEffect);
                }
                w.Write(ShotsClipped);
                w.Write((ushort)Bullets.Count);
                foreach (Visual v in Bullets)
                {
                    w.Write(v.Id); v.Pose.Write(w); w.Write((ushort)v.Model); w.Write(v.Team);
                }
            }
            if (buffer.Length > Room.FrameLimit) throw new InvalidDataException("场景帧过大");
            return buffer.ToArray();
        }

        private static int Count(int value, int limit)
        {
            if (value < 0 || value > limit) throw new InvalidDataException("场景数据超出范围");
            return value;
        }

        internal static float Number(BinaryReader r, float min = -100000f, float max = 100000f)
        {
            float value = r.ReadSingle();
            if (!(value >= min && value <= max)) throw new InvalidDataException("场景数据含无效数值");
            return value;
        }

        private int ReadId(BinaryReader r)
        {
            int id = r.ReadInt32();
            if (id <= 0 || !ids.Add(id)) throw new InvalidDataException("场景物体编号无效");
            return id;
        }

        public void Decode(byte[] data, Match game)
        {
            if (data == null || data.Length > Room.FrameLimit) throw new InvalidDataException("场景帧长度无效");
            ClearObjects();
            using (var r = new BinaryReader(new MemoryStream(data, false)))
            {
                Round = r.ReadInt32();
                Map = (Arena)r.ReadByte();
                if (Round != game.Round || Map != game.Map) throw new InvalidDataException("场景与当前对局不符");
                Remaining = Number(r, 0);
                San = Number(r);
                HasDreamer = r.ReadBoolean();
                if (HasDreamer)
                {
                    Dreamer = ScenePose.Read(r);
                    StartTime = Number(r, -1);
                    StopTime = Number(r, -1);
                }
                int count = Count(r.ReadByte(), Match.Capacity);
                if (count != game.Count()) throw new InvalidDataException("参战名单已变化");
                ids.Clear();
                for (int i = 0; i < count; i++)
                {
                    byte id = r.ReadByte();
                    if (game.Get(id) == null || !ids.Add(id)) throw new InvalidDataException("角色与席位不符");
                    Actors.Add(new Actor
                    {
                        Id = id, Pose = ScenePose.Read(r), Hp = Count(r.ReadInt32(), 100000),
                        Cooldown = Number(r, 0), Feedback = r.ReadByte(), Walking = r.ReadBoolean(), Attacking = r.ReadBoolean()
                    });
                }
                ids.Clear();
                if (Map == Arena.Tiles)
                {
                    PatternTime = Number(r, 0f, 100000f);
                    SkillId = (byte)Count(r.ReadByte(), 5);
                    SkillTime = Number(r, 0f, SkillId == 0 ? 0f : 100000f);
                    for (int i = 0; i < Owners.Length; i += 4)
                    {
                        int bits = r.ReadByte();
                        for (int j = 0; j < 4; j++) Owners[i+j] = (byte)Count((bits >> (j * 2)) & 3, 2);
                    }
                }
                else if (Map == Arena.Swarm)
                {
                    Spawned = Count(r.ReadInt32(), 100000);
                    SafeTime = Number(r, 0);
                    count = Count(r.ReadByte(), MaxBugs);
                    for (int i = 0; i < count; i++) Bugs.Add(new Visual { Id = ReadId(r), Pose = ScenePose.Read(r) });
                }
                else if (Map == Arena.Domino)
                {
                    Connected = r.ReadBoolean(); Cascading = r.ReadBoolean(); Hand = ScenePose.Read(r);
                    Route = r.ReadInt32(); RouteCount = Count(r.ReadInt32(), 1024);
                    Filled = Count(r.ReadInt32(), 65535); Slots = Count(r.ReadInt32(), 65535); Growth = Number(r);
                    count = Count(r.ReadUInt16(), MaxPieces);
                    for (int i = 0; i < count; i++)
                    {
                        Pieces.Add(new Piece
                        {
                            Id = ReadId(r), Pose = ScenePose.Read(r), Color = (byte)Count(r.ReadByte(), 5),
                            State = (byte)Count(r.ReadByte(), 2), Final = r.ReadBoolean(),
                            Route = r.ReadInt16(), Slot = r.ReadInt16(), Weight = Number(r, 0.001f),
                            Balance = Number(r), FallX = Number(r, -1.01f, 1.01f), FallZ = Number(r, -1.01f, 1.01f)
                        });
                    }
                }
                else throw new InvalidDataException("地图不存在");
                ids.Clear();
                count = Count(r.ReadByte(), MaxLines);
                for (int i = 0; i < count; i++)
                    Lines.Add(new Visual { Id = ReadId(r), Pose = ScenePose.Read(r), Time = Number(r, -1) });
                ids.Clear();
                count = Count(r.ReadByte(), MaxAreas);
                for (int i = 0; i < count; i++)
                {
                    var area = new Area
                    {
                        Id = ReadId(r), X = Number(r), Y = Number(r), Z = Number(r),
                        Range = AreaRange.Read(r), Duration = Number(r), Remaining = Number(r),
                        WarningEffect = r.ReadInt32(), ImpactEffect = r.ReadInt32()
                    };
                    area.Validate();
                    Areas.Add(area);
                }
                ids.Clear();
                ShotsClipped = r.ReadBoolean();
                count = Count(r.ReadUInt16(), MaxBullets);
                for (int i = 0; i < count; i++)
                    Bullets.Add(new Visual { Id = ReadId(r), Pose = ScenePose.Read(r), Model = r.ReadUInt16(), Team = (byte)Count(r.ReadByte(), 2) });
                if (r.BaseStream.Position != data.Length) throw new InvalidDataException("场景数据未完整匹配");
            }
        }
    }
}
