﻿using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor.Bullet
{
    /// <summary>
    /// 子弹配置数据库：运行时加载唯一的 <see cref="BulletConfigTable"/> 表资产，
    /// 建立「编号 -> 配置」「名称 -> 配置」索引，供工厂/武器/AI 按编号取配置。
    ///
    /// 约定：表资产放在 <c>Resources/Config/BulletConfigTable.asset</c>
    /// （即 Resources 相对路径 <see cref="TableResourcePath"/>）。
    /// </summary>
    public static class BulletConfigDatabase
    {
        /// <summary>子弹配置表在 Resources 下的相对路径（不含扩展名）。</summary>
        public const string TableResourcePath = "Config/BulletConfigTable";

        private static Dictionary<int, BulletConfig> _byId;
        private static Dictionary<string, BulletConfig> _byName;

        /// <summary>确保已加载。首次访问时懒加载。</summary>
        public static void EnsureLoaded()
        {
            if (_byId != null)
            {
                return;
            }

            _byId = new Dictionary<int, BulletConfig>();
            _byName = new Dictionary<string, BulletConfig>();

            BulletConfigTable table = Resources.Load<BulletConfigTable>(TableResourcePath);
            if (table == null)
            {
                Debug.LogError($"[BulletConfigDatabase] 找不到子弹配置表：Resources/{TableResourcePath}.asset");
                return;
            }

            foreach (BulletConfig config in table.bullets)
            {
                if (config == null)
                {
                    continue;
                }

                if (_byId.ContainsKey(config.id))
                {
                    Debug.LogWarning($"[BulletConfigDatabase] 子弹编号重复：id={config.id}（{config.bulletName}），已跳过。");
                }
                else
                {
                    _byId.Add(config.id, config);
                }

                if (!string.IsNullOrEmpty(config.bulletName) && !_byName.ContainsKey(config.bulletName))
                {
                    _byName.Add(config.bulletName, config);
                }
            }

            Debug.Log($"[BulletConfigDatabase] 已加载 {_byId.Count} 条子弹配置（来自 {TableResourcePath}）。");
        }

        /// <summary>按编号取配置，找不到返回 null。</summary>
        public static BulletConfig Get(int id)
        {
            EnsureLoaded();
            return _byId != null && _byId.TryGetValue(id, out BulletConfig config) ? config : null;
        }

        /// <summary>按名称取配置，找不到返回 null。</summary>
        public static BulletConfig Get(string bulletName)
        {
            EnsureLoaded();
            return _byName != null && _byName.TryGetValue(bulletName, out BulletConfig config) ? config : null;
        }

        /// <summary>所有配置。</summary>
        public static IEnumerable<BulletConfig> All
        {
            get
            {
                EnsureLoaded();
                return _byId != null ? _byId.Values : new List<BulletConfig>();
            }
        }

        /// <summary>返回所有配置，保持表中的顺序（用于 UI 列表）。</summary>
        public static IReadOnlyList<BulletConfig> AllOrdered
        {
            get
            {
                BulletConfigTable table = Resources.Load<BulletConfigTable>(TableResourcePath);
                return table != null ? table.bullets : new List<BulletConfig>();
            }
        }

        /// <summary>强制重新加载（编辑器改表后可调用）。</summary>
        public static void Reload()
        {
            _byId = null;
            _byName = null;
            EnsureLoaded();
        }
    }
}
