using System;
using System.IO;

namespace DreamNet
{
    internal static class Snapshot
    {
        public static void Write(BinaryWriter w, Match m, bool sceneBattle = false)
        {
            w.Write((byte)m.Map);
            w.Write((byte)m.State);
            w.Write(m.Round);
            w.Write(m.Tick);
            w.Write(m.Remaining);
            w.Write((byte)m.Winner);
            w.Write(m.Notice);
            foreach (Runner p in m.Players)
            {
                w.Write(p != null);
                if (p == null) continue;
                w.Write(p.Name);
                w.Write((byte)p.Team);
                w.Write(p.Ready);
                if (sceneBattle)
                {
                    w.Write(p.CharacterId);
                    w.Write(p.WeaponId);
                    w.Write(p.HintTime);
                    if (p.HintTime > 0) w.Write(p.Hint);
                    continue;
                }
                w.Write(p.X);
                w.Write(p.Z);
                w.Write(p.CastX);
                w.Write(p.CastZ);
                w.Write(p.Cooldown);
                w.Write(p.Pulse);
                w.Write(p.HintTime);
                if (p.HintTime > 0) w.Write(p.Hint);
            }
            if (sceneBattle || m.State == Phase.Lobby) return;
            if (m.Map == Arena.Tiles)
            {
                for (int i = 0; i < m.Tiles.Length; i += 8)
                {
                    int mask = 0;
                    for (int bit = 0; bit < 8; bit++) if (m.Tiles[i + bit] == Side.Angel) mask |= 1 << bit;
                    w.Write((byte)mask);
                }
            }
            else if (m.Map == Arena.Domino)
            {
                w.Write(m.Dealt);
                w.Write(m.Wave);
                w.Write(m.LiveLanes);
                w.Write(m.Reset);
                foreach (Card c in m.Cards)
                {
                    w.Write((byte)c.Kind);
                    w.Write((byte)c.Shield);
                    w.Write(c.Down);
                }
            }
            else
            {
                w.Write(m.Spawned);
                w.Write(m.ClearTicks);
                w.Write((byte)m.Bugs.Count);
                foreach (Bug b in m.Bugs)
                {
                    w.Write(b.Id);
                    w.Write(b.X);
                    w.Write(b.Z);
                }
            }
        }

        private static int Range(int n, int max)
        {
            if (n < 0 || n > max) throw new InvalidDataException("房间数据超出范围");
            return n;
        }

        private static float Coordinate(BinaryReader r, int max)
        {
            float value = r.ReadSingle();
            if (!(value >= 0 && value <= max)) throw new InvalidDataException("位置无效");
            return value;
        }

        public static string Text(BinaryReader r)
        {
            string value = r.ReadString();
            if (value.Length > 96) throw new InvalidDataException("文字过长");
            return value;
        }

        public static Match Read(BinaryReader r, bool sceneBattle = false, Func<int, int, bool> validSelection = null)
        {
            if (validSelection == null) validSelection = SceneRules.StandardSelection;
            var m = new Match(validSelection);
            m.Map = (Arena)Range(r.ReadByte(), 2);
            m.State = (Phase)Range(r.ReadByte(), 3);
            m.Round = Range(r.ReadInt32(), int.MaxValue);
            m.Tick = Range(r.ReadInt32(), 600 * Match.Rate);
            m.Remaining = Range(r.ReadInt32(), 600 * Match.Rate);
            m.Winner = (Side)Range(r.ReadByte(), 2);
            m.Notice = Text(r);
            for (byte i = 0; i < Match.Capacity; i++)
            {
                if (!r.ReadBoolean()) continue;
                var p = new Runner { Id = (byte)(i + 1) };
                p.Name = Labels.CleanName(Text(r));
                p.Team = (Side)Range(r.ReadByte(), 2);
                p.Ready = r.ReadBoolean();
                if (sceneBattle)
                {
                    p.CharacterId = r.ReadInt32();
                    p.WeaponId = r.ReadInt32();
                    if (!validSelection(p.CharacterId, p.WeaponId) || !SceneRules.CanChooseCharacter(p.CharacterId, p.Team))
                        throw new InvalidDataException("房间的角色与阵营或配置不匹配");
                    p.HintTime = Range(r.ReadInt32(), Match.Rate * 5);
                    if (p.HintTime > 0) p.Hint = Text(r);
                    m.Players[i] = p;
                    continue;
                }
                p.X = Coordinate(r, Board.Width);
                p.Z = Coordinate(r, Board.Depth);
                p.CastX = Coordinate(r, Board.Width);
                p.CastZ = Coordinate(r, Board.Depth);
                p.Cooldown = Range(r.ReadInt32(), Match.Rate * 30);
                p.Pulse = Range(r.ReadInt32(), Match.PulseTicks);
                p.HintTime = Range(r.ReadInt32(), Match.Rate * 5);
                if (p.HintTime > 0) p.Hint = Text(r);
                m.Players[i] = p;
            }
            if (sceneBattle || m.State == Phase.Lobby) return m;
            if (m.Map == Arena.Tiles)
            {
                for (int i = 0; i < m.Tiles.Length; i += 8)
                {
                    int mask = r.ReadByte();
                    for (int bit = 0; bit < 8; bit++) m.Tiles[i + bit] = (mask & (1 << bit)) != 0 ? Side.Angel : Side.Demon;
                }
            }
            else if (m.Map == Arena.Domino)
            {
                m.Dealt = Range(r.ReadInt32(), Board.CardCount);
                m.Wave = Range(r.ReadInt32(), 128);
                m.LiveLanes = Range(r.ReadInt32(), 7);
                m.Reset = Range(r.ReadInt32(), Match.Rate * 2);
                for (int i = 0; i < m.Cards.Length; i++)
                {
                    m.Cards[i].Kind = (CardKind)Range(r.ReadByte(), 3);
                    m.Cards[i].Shield = r.ReadByte();
                    m.Cards[i].Down = r.ReadBoolean();
                }
            }
            else
            {
                m.Spawned = Range(r.ReadInt32(), Board.Quota);
                m.ClearTicks = Range(r.ReadInt32(), Board.ClearSeconds * Match.Rate);
                int count = Range(r.ReadByte(), Board.Limit);
                for (int i = 0; i < count; i++)
                {
                    m.Bugs.Add(new Bug { Id = Range(r.ReadInt32(), 4096), X = Coordinate(r, Board.Width), Z = Coordinate(r, Board.Depth) });
                }
            }
            return m;
        }
    }
}
