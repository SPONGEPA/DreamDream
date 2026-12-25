using System;
using UnityEngine;

namespace Script.Charactor
{
    /// <summary>
    /// 单条武器配置（数据驱动，"一行"数据）。
    ///
    /// 与 <see cref="Bullet.BulletConfig"/> 一样是普通的 <see cref="SerializableAttribute"/> 类，
    /// **不是独立资产**：所有武器配置集中在一个 <see cref="WeaponConfigTable"/> 表里成行编辑。
    ///
    /// 武器通过 <see cref="bulletId"/> 引用子弹配置，换子弹只需改编号。
    /// </summary>
    [Serializable]
    public class WeaponConfig
    {
        [Header("标识")]
        [Tooltip("武器编号，全局唯一。")]
        public int id = 0;

        [Tooltip("武器名称。")]
        public string weaponName = "NewWeapon";

        [TextArea] [Tooltip("说明（仅编辑器备注用）。")]
        public string description = "";

        [Header("弹药")]
        [Tooltip("使用的子弹编号（对应 BulletConfig.id）。")]
        public int bulletId = 0;

        [Header("开火")]
        [Tooltip("开火间隔（秒）。越小射速越快。")]
        public float fireRate = 0.5f;

        [Tooltip("发射形态。")]
        public WeaponFireMode fireMode = WeaponFireMode.Single;

        [Header("散射参数（仅 Spread 生效）")]
        [Tooltip("单次发射子弹数。")]
        [Range(1, 20)] public int bulletNum = 3;

        [Tooltip("散射总张角（度），均匀分布。")]
        public float fireAngle = 60f;

        [Header("表现资源（可选，Resources 相对路径）")]
        [Tooltip("武器模型预制体路径（预留）。")]
        public string modelPrefabPath = "";

        [Tooltip("枪口特效预制体路径（预留）。")]
        public string muzzleEffectPath = "";

        [Tooltip("选武器 UI 图标路径（可选），相对于 Resources/UI/SelectPage/，例如 \"Weapon/shotGun3\"。")]
        public string iconSpritePath = "";
    }
}
