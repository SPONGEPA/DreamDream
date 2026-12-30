using System;
using DreamNet;

namespace Script.Map.BlackAndWhite
{
    public sealed class BlackAndWhiteScore
    {
        private const int Columns = SceneRules.TileColumns, Rows = SceneRules.TileRows;
        private readonly byte[] _owners = new byte[SceneRules.TileCount];
        private readonly byte[] _claims = new byte[SceneRules.TileCount];
        private readonly byte[] _standing = new byte[SceneRules.TileCount];
        private readonly byte[] _previous = new byte[SceneRules.TileCount];
        private readonly Action<int, byte> _paint;

        public int White { get; private set; }
        public int Black { get; private set; }
        public float Remaining { get; internal set; }

        public BlackAndWhiteScore(Action<int, byte> paint = null)
        {
            _paint = paint;
            Remaining = SceneRules.TileSeconds;
            for (int i = 0; i < _owners.Length; i++)
            {
                _owners[i] = (byte)(1 + (i % Columns + i / Columns) % 2);
                if (_owners[i] == 1) White++;
                else Black++;
            }
        }

        public int OwnerAt(int index) { return _owners[index]; }

        public bool Claim(int index, int race, bool area = false)
        {
            if (Remaining <= 0 || index < 0 || index >= _owners.Length || (race != 1 && race != 2)) return false;
            if (!area)
            {
                _standing[index] |= (byte)race;
                return true;
            }
            int radius = race == 1 ? 2 : 1;
            for (int dz = -radius; dz <= radius; dz++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                if (race == 1 && dx != 0 && dz != 0) continue;
                int x = index % Columns + dx, z = index / Columns + dz;
                if (x >= 0 && x < Columns && z >= 0 && z < Rows)
                    _claims[z * Columns + x] |= (byte)race;
            }
            return true;
        }

        public void Advance(float seconds)
        {
            if (Remaining <= 0) return;
            for (int i = 0; i < _claims.Length; i++)
            {
                byte side = _previous[i] != 0 ? _previous[i] : _claims[i];
                _previous[i] = _standing[i];
                _standing[i] = _claims[i] = 0;
                if (!Pressed(i) && (side == 1 || side == 2)) SetOwner(i, side);
            }
            Remaining = Math.Max(0f, Remaining - Math.Max(0f, seconds));
        }

        public bool Pressed(int index) => _previous[index] != 0;

        internal void SetOwner(int index, byte side)
        {
            if (side != 1 && side != 2) return;
            byte before = _owners[index];
            if (side == before) return;
            if (before == 1) White--;
            if (before == 2) Black--;
            _owners[index] = side;
            if (side == 1) White++;
            if (side == 2) Black++;
            if (_paint != null) _paint(index, side);
        }

        public int CheckMission()
        {
            if (Remaining > 0) return 0;
            return White == Black ? -1 : White > Black ? 1 : 2;
        }
    }
}
