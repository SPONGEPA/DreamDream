using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 武器配置表（唯一的武器数据资产）。像一张 Excel 表：一行 = 一把武器（<see cref="WeaponConfig"/>）。
    ///
    /// 右键 Create/Weapon/Weapon Config Table 创建，放到
    /// <c>Resources/Config/WeaponConfigTable.asset</c>（见 <see cref="WeaponConfigDatabase.TableResourcePath"/>）。
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponConfigTable", menuName = "Weapon/Weapon Config Table", order = 0)]
    public class WeaponConfigTable : ScriptableObject
    {
        [Tooltip("所有武器配置，一行一把。id / weaponName 需唯一。")]
        public List<WeaponConfig> weapons = new List<WeaponConfig>();
    }
}
