using System.Collections.Generic;
using UnityEngine;

namespace Script.Map
{
    /// <summary>
    /// 地图配置数据库。运行时懒加载 <see cref="MapConfigTable"/>，
    /// 建立 id / mapName 双索引。
    /// 约定：表资产放在 <c>Resources/Config/MapConfigTable.asset</c>。
    /// </summary>
    public static class MapConfigDatabase
    {
        public const string TableResourcePath = "Config/MapConfigTable";

        private static Dictionary<int, MapConfig> _byId;
        private static Dictionary<string, MapConfig> _byName;
        private static MapConfigTable _table;

        public static void EnsureLoaded()
        {
            if (_byId != null) return;

            _byId   = new Dictionary<int, MapConfig>();
            _byName = new Dictionary<string, MapConfig>();
            _table  = Resources.Load<MapConfigTable>(TableResourcePath);

            if (_table == null)
            {
                Debug.LogError($"[MapConfigDatabase] 找不到地图配置表：Resources/{TableResourcePath}.asset");
                return;
            }

            foreach (MapConfig config in _table.maps)
            {
                if (config == null) continue;

                if (_byId.ContainsKey(config.id))
                    Debug.LogWarning($"[MapConfigDatabase] 地图编号重复：id={config.id}（{config.mapName}），已跳过。");
                else
                    _byId.Add(config.id, config);

                if (!string.IsNullOrEmpty(config.mapName) && !_byName.ContainsKey(config.mapName))
                    _byName.Add(config.mapName, config);
            }

            Debug.Log($"[MapConfigDatabase] 已加载 {_byId.Count} 条地图配置。");
        }

        public static MapConfig Get(int id)
        {
            EnsureLoaded();
            return _byId != null && _byId.TryGetValue(id, out MapConfig c) ? c : null;
        }

        public static MapConfig Get(string mapName)
        {
            EnsureLoaded();
            return _byName != null && _byName.TryGetValue(mapName, out MapConfig c) ? c : null;
        }

        /// <summary>保持表中顺序，用于选图 UI 列表。</summary>
        public static IReadOnlyList<MapConfig> AllOrdered
        {
            get
            {
                EnsureLoaded();
                return _table != null ? _table.maps : new List<MapConfig>();
            }
        }

        public static void Reload()
        {
            _byId = null;
            _byName = null;
            _table = null;
            EnsureLoaded();
        }
    }
}
