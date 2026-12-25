﻿using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 武器配置数据库：运行时加载唯一的 <see cref="WeaponConfigTable"/> 表资产，
    /// 建立「编号/名称 -> 配置」索引。
    ///
    /// 约定：表资产放在 <c>Resources/Config/WeaponConfigTable.asset</c>。
    /// </summary>
    public static class WeaponConfigDatabase
    {
        public const string TableResourcePath = "Config/WeaponConfigTable";

        private static Dictionary<int, WeaponConfig> _byId;
        private static Dictionary<string, WeaponConfig> _byName;

        public static void EnsureLoaded()
        {
            if (_byId != null)
            {
                return;
            }

            _byId = new Dictionary<int, WeaponConfig>();
            _byName = new Dictionary<string, WeaponConfig>();

            WeaponConfigTable table = Resources.Load<WeaponConfigTable>(TableResourcePath);
            if (table == null)
            {
                Debug.LogError($"[WeaponConfigDatabase] 找不到武器配置表：Resources/{TableResourcePath}.asset");
                return;
            }

            foreach (WeaponConfig config in table.weapons)
            {
                if (config == null)
                {
                    continue;
                }

                if (_byId.ContainsKey(config.id))
                {
                    Debug.LogWarning($"[WeaponConfigDatabase] 武器编号重复：id={config.id}（{config.weaponName}），已跳过。");
                }
                else
                {
                    _byId.Add(config.id, config);
                }

                if (!string.IsNullOrEmpty(config.weaponName) && !_byName.ContainsKey(config.weaponName))
                {
                    _byName.Add(config.weaponName, config);
                }
            }

            Debug.Log($"[WeaponConfigDatabase] 已加载 {_byId.Count} 条武器配置（来自 {TableResourcePath}）。");
        }

        public static WeaponConfig Get(int id)
        {
            EnsureLoaded();
            return _byId != null && _byId.TryGetValue(id, out WeaponConfig config) ? config : null;
        }

        public static WeaponConfig Get(string weaponName)
        {
            EnsureLoaded();
            return _byName != null && _byName.TryGetValue(weaponName, out WeaponConfig config) ? config : null;
        }

        public static IEnumerable<WeaponConfig> All
        {
            get
            {
                EnsureLoaded();
                return _byId != null ? _byId.Values : new List<WeaponConfig>();
            }
        }

        /// <summary>返回所有配置，保持表中的顺序（用于 UI 列表）。</summary>
        public static IReadOnlyList<WeaponConfig> AllOrdered
        {
            get
            {
                WeaponConfigTable table = Resources.Load<WeaponConfigTable>(TableResourcePath);
                return table != null ? table.weapons : new List<WeaponConfig>();
            }
        }

        public static void Reload()
        {
            _byId = null;
            _byName = null;
            EnsureLoaded();
        }
    }
}
