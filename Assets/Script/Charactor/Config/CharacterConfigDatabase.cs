using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 角色配置数据库：运行时加载唯一的 <see cref="CharacterConfigTable"/> 表资产，
    /// 建立「编号 / 名称 -> 配置」索引。
    ///
    /// 约定：表资产放在 <c>Resources/Config/CharacterConfigTable.asset</c>。
    /// </summary>
    public static class CharacterConfigDatabase
    {
        public const string TableResourcePath = "Config/CharacterConfigTable";

        private static Dictionary<int, CharacterConfig> _byId;
        private static Dictionary<string, CharacterConfig> _byName;

        public static void EnsureLoaded()
        {
            if (_byId != null)
            {
                return;
            }

            _byId = new Dictionary<int, CharacterConfig>();
            _byName = new Dictionary<string, CharacterConfig>();

            CharacterConfigTable table = Resources.Load<CharacterConfigTable>(TableResourcePath);
            if (table == null)
            {
                Debug.LogError($"[CharacterConfigDatabase] 找不到角色配置表：Resources/{TableResourcePath}.asset");
                return;
            }

            foreach (CharacterConfig config in table.characters)
            {
                if (config == null)
                {
                    continue;
                }

                if (_byId.ContainsKey(config.id))
                {
                    Debug.LogWarning($"[CharacterConfigDatabase] 角色编号重复：id={config.id}（{config.characterName}），已跳过。");
                }
                else
                {
                    _byId.Add(config.id, config);
                }

                if (!string.IsNullOrEmpty(config.characterName) && !_byName.ContainsKey(config.characterName))
                {
                    _byName.Add(config.characterName, config);
                }
            }

            Debug.Log($"[CharacterConfigDatabase] 已加载 {_byId.Count} 条角色配置（来自 {TableResourcePath}）。");
        }

        public static CharacterConfig Get(int id)
        {
            EnsureLoaded();
            return _byId != null && _byId.TryGetValue(id, out CharacterConfig config) ? config : null;
        }

        public static CharacterConfig Get(string characterName)
        {
            EnsureLoaded();
            return _byName != null && _byName.TryGetValue(characterName, out CharacterConfig config) ? config : null;
        }

        /// <summary>返回所有配置，保持表中的顺序（用于选角 UI 列表）。</summary>
        public static IReadOnlyList<CharacterConfig> All
        {
            get
            {
                EnsureLoaded();
                CharacterConfigTable table = Resources.Load<CharacterConfigTable>(TableResourcePath);
                return table != null ? table.characters : new List<CharacterConfig>();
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
