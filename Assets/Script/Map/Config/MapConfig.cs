using System;
using System.Collections.Generic;
using UnityEngine;

namespace Script.Map
{
    /// <summary>
    /// 单条地图配置（数据驱动）。
    /// 一行 = 一张地图，集中在 <see cref="MapConfigTable"/> 里编辑。
    /// </summary>
    [Serializable]
    public class MapConfig
    {
        [Header("标识")]
        [Tooltip("地图编号，全局唯一。")]
        public int id = 0;

        [Tooltip("地图名称（内部 key，与 MapRuleHandler 注册名对应）。全局唯一。")]
        public string mapName = "NewMap";

        [Tooltip("UI 显示名（中文）。")]
        public string displayName = "新地图";

        [TextArea]
        [Tooltip("地图介绍文本（选图 UI 描述）。")]
        public string description = "";

        [Header("资源路径（Resources 相对路径，不含扩展名）")]
        [Tooltip("地图场景中 Boss/Dreamer prefab 路径。")]
        public string dreamerPrefabPath = "";

        [Tooltip("选图 UI 预览图路径（可选）。")]
        public string iconSpritePath = "";

        [Header("规则")]
        [Tooltip("规则处理器类全名（如 Script.Map.CockroachesSeaRuleHandler）。运行时通过反射实例化。")]
        public string ruleHandlerTypeName = "";

        [Header("任务配置")]
        [Tooltip("每个种族/角色的任务列表。race 字段与 ICharacter.GetRace() 对应。")]
        public List<MissionConfig> missions = new List<MissionConfig>();

        [Header("场地布局")]
        [Tooltip("战斗场地的生成参数。开局时由 MapSceneBuilder 按此从零搭建场景。")]
        public MapArenaConfig arena = new MapArenaConfig();

        [Header("玩法参数（覆盖 RuleHandler 的字段默认值）")]
        [Tooltip("开局由 MapRuleHandler.ApplyConfigParams 反射写回 handler。字段名在 Inspector 里从下拉选，不要手打。")]
        public List<MapParam> parameters = new List<MapParam>();
    }

    /// <summary>
    /// 一条玩法参数：把 <see cref="MapConfig.ruleHandlerTypeName"/> 那个 handler 上的
    /// 某个 public 字段改成指定值。
    ///
    /// handler 是反射实例化出来的、没有 Inspector，以前调一个数值（比如多米诺的放牌间隔）
    /// 只能改代码默认值。有了这张表，策划在 <c>MapConfigTable.asset</c> 里就能调。
    ///
    /// 值统一按文本存，开局按字段的真实类型解析（float / int / bool / string / enum）。
    /// 自定义 Inspector（<c>MapParamDrawer</c>）会反射出字段列表做下拉，并按类型换控件，
    /// 所以拼错字段名这件事在编辑期就不会发生。
    /// </summary>
    [Serializable]
    public class MapParam
    {
        [Tooltip("RuleHandler 上的 public 字段名。")]
        public string field = "";

        [Tooltip("值（文本形式，开局按字段类型解析）。")]
        public string value = "";
    }
}
