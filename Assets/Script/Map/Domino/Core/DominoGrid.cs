using System.Collections.Generic;
using UnityEngine;

namespace Script.Map.Domino
{
    /// <summary>
    /// 空间均匀网格（策划案 §6.5.2）。
    ///
    /// 桌面按 cellSize（= 最大牌高）划格，每张牌登记到所在格。
    /// 找候选邻居时只遍历查询半径覆盖的格子，把建边从 O(n²) 降到 O(n·k)。
    ///
    /// 刻意**不用** Physics.OverlapSphere：链条判定纯数学，不需要物理引擎参与，
    /// 自己算距离既更快也更可控（不受 Layer / 触发器状态影响）。
    /// </summary>
    public class DominoGrid
    {
        private readonly float _cellSize;
        private readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
        private readonly Dictionary<int, long> _keyOf = new Dictionary<int, long>();

        /// <summary>复用的查询结果缓冲，避免每次建边都产生 GC。</summary>
        private readonly List<int> _queryBuffer = new List<int>(64);

        public DominoGrid(float cellSize)
        {
            _cellSize = Mathf.Max(0.5f, cellSize);
        }

        public int Count => _keyOf.Count;

        public void Clear()
        {
            _cells.Clear();
            _keyOf.Clear();
        }

        /// <summary>把一个节点登记到它所在的格子。</summary>
        public void Insert(int id, Vector3 position)
        {
            long key = KeyOf(position);
            if (_keyOf.TryGetValue(id, out long old))
            {
                if (old == key) return;
                RemoveFromCell(old, id);
            }

            if (!_cells.TryGetValue(key, out List<int> list))
            {
                list = new List<int>(8);
                _cells[key] = list;
            }

            list.Add(id);
            _keyOf[id] = key;
        }

        public void Remove(int id)
        {
            if (!_keyOf.TryGetValue(id, out long key)) return;
            RemoveFromCell(key, id);
            _keyOf.Remove(id);
        }

        /// <summary>
        /// 查询以 center 为中心、radius 为半径的方形邻域内的所有节点 id。
        /// 返回的是内部复用缓冲，调用方必须在下一次查询前用完。
        /// </summary>
        public List<int> Query(Vector3 center, float radius)
        {
            _queryBuffer.Clear();

            int minX = Mathf.FloorToInt((center.x - radius) / _cellSize);
            int maxX = Mathf.FloorToInt((center.x + radius) / _cellSize);
            int minZ = Mathf.FloorToInt((center.z - radius) / _cellSize);
            int maxZ = Mathf.FloorToInt((center.z + radius) / _cellSize);

            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (_cells.TryGetValue(Key(x, z), out List<int> list))
                    {
                        _queryBuffer.AddRange(list);
                    }
                }
            }

            return _queryBuffer;
        }

        private void RemoveFromCell(long key, int id)
        {
            if (!_cells.TryGetValue(key, out List<int> list)) return;
            list.Remove(id);
            if (list.Count == 0) _cells.Remove(key);
        }

        private long KeyOf(Vector3 position)
        {
            int x = Mathf.FloorToInt(position.x / _cellSize);
            int z = Mathf.FloorToInt(position.z / _cellSize);
            return Key(x, z);
        }

        private static long Key(int x, int z)
        {
            // 两个 int 打包成一个 long，避免 Vector2Int 装箱与哈希碰撞。
            return ((long)x << 32) ^ (uint)z;
        }
    }
}
