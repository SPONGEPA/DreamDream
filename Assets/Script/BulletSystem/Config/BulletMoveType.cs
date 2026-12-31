namespace Script.Charactor.Bullet
{
    /// <summary>
    /// 子弹运动类型。数据驱动的运动行为枚举：
    /// 每个枚举值对应一个 <see cref="IBulletMoveStrategy"/> 运动策略。
    /// 新增运动方式时：在此加枚举 + 写一个策略 + 在 <see cref="BulletMoveStrategyFactory"/> 注册即可，
    /// 不再需要为每种子弹新建一个 MonoBehaviour 子类。
    /// </summary>
    public enum BulletMoveType
    {
        /// <summary>直线飞行（靠初速度，Move 每帧不做处理）。等价于旧的 NormalBullet。</summary>
        Straight = 0,

        /// <summary>追踪最近的异阵营目标。等价于旧的 TrackingBullet。</summary>
        Tracking = 1,
        ParabolicRoll = 2,
    }
}
