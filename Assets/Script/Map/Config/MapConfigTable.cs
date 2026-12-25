using System.Collections.Generic;
using UnityEngine;

namespace Script.Map
{
    /// <summary>
    /// 地图配置表。右键 Create/Map/Map Config Table 创建，
    /// 放到 <c>Resources/Config/MapConfigTable.asset</c>。
    /// </summary>
    [CreateAssetMenu(fileName = "MapConfigTable", menuName = "Map/Map Config Table", order = 0)]
    public class MapConfigTable : ScriptableObject
    {
        [Tooltip("所有地图配置，一行一张。id / mapName 需唯一。")]
        public List<MapConfig> maps = new List<MapConfig>();
    }
}
