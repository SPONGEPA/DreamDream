using System;
using System.IO;

namespace DreamNet
{
    public struct BattleInput
    {
        public float X, Z, AimX, AimY, AimZ;
        public bool HasAim, FireHeld, FireTap, SkillHeld, SkillTap, MapTap;
        public float? WeaponYawRadians;

        internal bool Pressed { get { return FireTap || SkillTap || MapTap; } }

        public bool HasMapAim { get; private set; }
        public bool MapAimIsCurrent { get; private set; }
        public float MapAimX { get; private set; }
        public float MapAimY { get; private set; }
        public float MapAimZ { get; private set; }

        internal void ClearPresses()
        {
            MapTap = FireTap = SkillTap = false;
            HasMapAim = false;
        }

        internal void CaptureMapAim()
        {
            MapAimIsCurrent = MapTap;
            HasMapAim = MapTap && HasAim;
            MapAimX = AimX;
            MapAimY = AimY;
            MapAimZ = AimZ;
        }

        internal void MergePresses(BattleInput previous)
        {
            FireTap |= previous.FireTap;
            SkillTap |= previous.SkillTap;
            if (!MapTap && previous.MapTap)
            {
                MapTap = true;
                HasMapAim = previous.HasMapAim;
                MapAimX = previous.MapAimX;
                MapAimY = previous.MapAimY;
                MapAimZ = previous.MapAimZ;
            }
        }

        internal void Write(BinaryWriter writer)
        {
            writer.Write(X);
            writer.Write(Z);
            writer.Write(AimX);
            bool splitAim = MapTap && HasAim && WeaponYawRadians.HasValue;
            writer.Write(splitAim ? WeaponYawRadians.Value : AimY);
            writer.Write(AimZ);
            writer.Write((byte)((HasAim ? 1 : 0) | (FireHeld ? 2 : 0) | (FireTap ? 4 : 0) |
                (SkillHeld ? 8 : 0) | (SkillTap ? 16 : 0) | (MapTap ? 32 : 0) | (splitAim ? 64 : 0)));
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
            if ((flags & 64) != 0 && input.MapTap && input.HasAim)
            {
                input.WeaponYawRadians = input.AimY;
                input.AimY = 0f;
            }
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
