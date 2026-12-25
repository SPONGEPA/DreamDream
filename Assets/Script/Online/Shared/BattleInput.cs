using System;
using System.IO;

namespace DreamNet
{
    public struct BattleInput
    {
        public float X, Z, AimX, AimY, AimZ;
        public bool HasAim, FireHeld, FireTap, SkillHeld, SkillTap, MapTap;

        internal bool Pressed { get { return FireTap || SkillTap || MapTap; } }

        internal void MergePresses(BattleInput previous)
        {
            FireTap |= previous.FireTap;
            SkillTap |= previous.SkillTap;
            MapTap |= previous.MapTap;
        }

        internal void Write(BinaryWriter writer)
        {
            writer.Write(X);
            writer.Write(Z);
            writer.Write(AimX);
            writer.Write(AimY);
            writer.Write(AimZ);
            writer.Write((byte)((HasAim ? 1 : 0) | (FireHeld ? 2 : 0) | (FireTap ? 4 : 0) |
                (SkillHeld ? 8 : 0) | (SkillTap ? 16 : 0) | (MapTap ? 32 : 0)));
        }

        internal static BattleInput Read(BinaryReader reader)
        {
            BattleInput input = new BattleInput();
            input.X = ReadValue(reader, 1.01f);
            input.Z = ReadValue(reader, 1.01f);
            input.AimX = ReadValue(reader, 512);
            input.AimY = ReadValue(reader, 512);
            input.AimZ = ReadValue(reader, 512);
            byte flags = reader.ReadByte();
            input.HasAim = (flags & 1) != 0;
            input.FireHeld = (flags & 2) != 0;
            input.FireTap = (flags & 4) != 0;
            input.SkillHeld = (flags & 8) != 0;
            input.SkillTap = (flags & 16) != 0;
            input.MapTap = (flags & 32) != 0;
            return input;
        }

        private static float ReadValue(BinaryReader reader, float limit)
        {
            float value = reader.ReadSingle();
            if (!(Math.Abs(value) <= limit)) throw new InvalidDataException("操作坐标超出场地范围");
            return value;
        }
    }
}
