using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 角色配置表（唯一的角色数据资产）。像一张 Excel 表：一行 = 一个角色（<see cref="CharacterConfig"/>）。
    ///
    /// 右键 Create/Character/Character Config Table 创建，放到
    /// <c>Resources/Config/CharacterConfigTable.asset</c>（见 <see cref="CharacterConfigDatabase.TableResourcePath"/>）。
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterConfigTable", menuName = "Character/Character Config Table", order = 0)]
    public class CharacterConfigTable : ScriptableObject
    {
        [Tooltip("所有角色配置，一行一个。id / characterName 需唯一。")]
        public List<CharacterConfig> characters = new List<CharacterConfig>();
    }
}
