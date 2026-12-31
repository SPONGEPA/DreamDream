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
        private readonly bool[] _groundContacts = new bool[SceneRules.TileCount];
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

        // Coordinates are in cells from the board's lower corner. Only the projectile owns lastCell;
        // marks from all projectiles are merged until the next Advance, including marks after a tick.
        public void GroundSegment(double x0, double z0, double x1, double z1, ref int lastCell)
        {
            if (Remaining <= 0) return;
            double dx = x1 - x0, dz = z1 - z0;
            int sx = Math.Sign(dx), sz = Math.Sign(dz);
            int x = StartCell(x0, sx, Columns), z = StartCell(z0, sz, Rows);
            while (true)
            {
                int cell = x >= 0 && x < Columns && z >= 0 && z < Rows ? z * Columns + x : -1;
                if (cell >= 0 && cell != lastCell) _groundContacts[cell] = true;
                lastCell = cell;

                // Recompute from the original segment (no accumulated error). Equal times cross
                // both boundaries together, never visiting either corner-only neighbour.
                double tx = sx == 0 ? double.PositiveInfinity : ((sx > 0 ? x + 1 : x) - x0) / dx;
                double tz = sz == 0 ? double.PositiveInfinity : ((sz > 0 ? z + 1 : z) - z0) / dz;
                double next = Math.Min(tx, tz);
                // Tiles include their lower edge. At a mixed-direction corner exactly at the
                // endpoint, defer entry to the next segment rather than paint a side neighbour.
                if (next > 1) return;
                bool crossX = tx == next, crossZ = tz == next;
                if (next == 1 && ((crossX && sx < 0) || (crossZ && sz < 0))) return;
                if (crossX) x += sx;
                if (crossZ) z += sz;
                if (x < -1 || x > Columns || z < -1 || z > Rows) return;
            }
        }

        private static int StartCell(double value, int direction, int limit)
        {
            // Start on the outgoing side of a shared vertex; collapse off-board runs to one cell.
            double index = direction < 0 ? Math.Ceiling(value) - 1 : Math.Floor(value);
            return (int)Math.Max(-1, Math.Min(limit, index));
        }

        public void Advance(float seconds)
        {
            if (Remaining <= 0) return;
            for (int i = 0; i < _claims.Length; i++)
            {
                byte side = _previous[i] != 0 ? _previous[i] : _claims[i];
                // A contested exit or skill (mask 3) also vetoes a roll, even though it paints nothing.
                if (side == 0 && _groundContacts[i]) side = (byte)(3 - _owners[i]);
                _groundContacts[i] = false;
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
