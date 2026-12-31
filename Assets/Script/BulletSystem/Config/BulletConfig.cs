using System;
using UnityEngine;

namespace Script.Charactor.Bullet
{
    /// <summary>
    /// 单条子弹配置（数据驱动的核心，"一行"数据）。
    ///
    /// 注意：这里是普通的 <see cref="SerializableAttribute"/> 类，**不是独立资产**。
    /// 所有子弹配置集中放在一个 <see cref="BulletConfigTable"/> 表资产的 List 里，
    /// 在 Inspector 里像 Excel 表一样成行编辑，只有一个文件，避免碎片化的 .asset。
    ///
    /// 资源统一用「字符串路径 + Resources.Load」索引（与项目现有约定一致），
    /// 路径均相对于任意 Resources 目录，且不带扩展名，例如 "Prefab/Bullet/NormalBulletModel"。
    /// </summary>
    [Serializable]
    public class BulletConfig
    {
        [Header("标识")]
        [Tooltip("子弹编号，全局唯一。武器/AI 用这个编号索引子弹。")]
        public int id = 0;

        [Tooltip("子弹名称。同时用作对象池的 key 与 IBullet.GetBulletName()，需保持唯一。")]
        public string bulletName = "NewBullet";

        [Tooltip("仅供弹幕模板使用，不在玩家的组装选项中显示。")]
        public bool patternOnly;

        [TextArea] [Tooltip("说明（仅编辑器备注用）。")]
        public string description = "";

        [Header("资源路径（Resources 相对路径，不含扩展名）")]
        [Tooltip("子弹运行时基础预制体：需带 Rigidbody + Collider(Trigger) + Renderer(含阵营材质) + DataBullet 组件。" +
                 "留空则使用 BulletFactory 的默认基础预制体路径。")]
        public string basePrefabPath = "Prefab/Bullet/DataBulletBase";

        [Tooltip("子弹模型（BulletGameObject 预制体，通常已自带拖尾/爆炸引用）。")]
        public string modelPrefabPath = "";

        [Tooltip("拖尾特效预制体（可选）。非空时覆盖模型自带的拖尾，作用于实例，不修改原资产。")]
        public string trailPrefabPath = "";

        [Tooltip("击中/爆炸特效预制体（可选）。非空时覆盖模型自带的爆炸。")]
        public string explosionPrefabPath = "";

        [Tooltip("选弹 UI 图标路径（可选），相对于 Resources/UI/SelectPage/，例如 \"Bullet/tracking\"。")]
        public string iconSpritePath = "";

        [Header("数值")]
        [Tooltip("伤害。")]
        public int damage = 1;

        [Tooltip("飞行速度。")]
        public float speed = 20f;

        [Tooltip("可反弹/碰撞次数，超过后销毁。0 表示碰到即销毁。")]
        public int collisionNum = 0;

        [Header("运动")]
        [Tooltip("运动类型，决定运行时使用哪个运动策略。")]
        public BulletMoveType moveType = BulletMoveType.Straight;

        [Tooltip("物理弹幕：接地轨迹可触发地图交互，不改变刚体模拟方式。")]
        public bool isPhysical;

        [Tooltip("追踪强度（仅 Tracking 生效），越大转向越快。")]
        [Range(0f, 3f)] public float trackPower = 1f;
    }
}
