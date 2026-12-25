using System;
using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 单条角色配置（数据驱动，"一行"数据）。
    /// 所有角色配置集中在一个 <see cref="CharacterConfigTable"/> 表里成行编辑。
    /// </summary>
    [Serializable]
    public class CharacterConfig
    {
        [Header("标识")]
        [Tooltip("角色编号，全局唯一。")]
        public int id = 0;

        [Tooltip("角色名称，同时作为选角 UI 显示名及 Resources 路径后缀。需全局唯一。")]
        public string characterName = "NewCharacter";

        [TextArea] [Tooltip("说明（选角 UI 描述文本）。")]
        public string description = "";

        [Header("种族")]
        [Tooltip("1 = 梦天使，2 = 梦恶魔。")]
        public int race = 1;

        [Header("数值")]
        [Tooltip("初始血量。")]
        public int hp = 10;

        [Tooltip("移动速度。")]
        public float speed = 5f;

        [Header("资源路径（Resources 相对路径，不含扩展名）")]
        [Tooltip("角色预制体路径，预制体上需挂 DataCharacter 组件。")]
        public string prefabPath = "";

        [Tooltip("选角 UI 图标路径（可选）。")]
        public string iconSpritePath = "";

        [Header("默认武器")]
        [Tooltip("默认武器编号（对应 WeaponConfigTable 里的 WeaponConfig.id）。仅在未从外部指定武器时生效。")]
        public int defaultWeaponId = 0;
    }
}
