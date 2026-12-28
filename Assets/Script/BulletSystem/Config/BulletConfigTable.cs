using System.Collections.Generic;
using UnityEngine;

namespace Script.Charactor.Bullet
{
    /// <summary>
    /// 子弹配置表（唯一的子弹数据资产）。像一张 Excel 表：一行 = 一颗子弹（<see cref="BulletConfig"/>）。
    ///
    /// 只需一个文件：右键 Create/Bullet/Bullet Config Table 创建，放到
    /// <c>Resources/Config/BulletConfigTable.asset</c>（路径见 <see cref="BulletConfigDatabase.TableResourcePath"/>）。
    /// 在 Inspector 里对 <see cref="bullets"/> 列表增删行即可维护所有子弹，不再需要一颗子弹一个 .asset。
    /// </summary>
    [CreateAssetMenu(fileName = "BulletConfigTable", menuName = "Bullet/Bullet Config Table", order = 0)]
    public class BulletConfigTable : ScriptableObject
    {
        [Tooltip("所有子弹配置，一行一颗。id / bulletName 需唯一。")]
        public List<BulletConfig> bullets = new List<BulletConfig>();
    }
}
