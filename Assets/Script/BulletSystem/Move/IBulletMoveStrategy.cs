namespace Script.Charactor.Bullet
{
    /// <summary>
    /// 子弹运动策略接口。用「策略模式」把不同运动方式从子弹本体里拆出来，
    /// 由 <see cref="BulletMoveType"/> 选择具体策略，实现数据驱动的运动行为。
    ///
    /// 策略实例是「无状态、可共享的单例」（见 <see cref="BulletMoveStrategyFactory"/>）：
    /// 任何 per-子弹的状态（如追踪目标）都存放在 <see cref="DataBullet"/> 上，策略只读写它，
    /// 因此同一个策略对象可以被成百上千颗子弹共用而互不干扰。
    /// </summary>
    public interface IBulletMoveStrategy
    {
        /// <summary>子弹被激活/生成时调用一次（用于初始化，如寻找追踪目标、设置初速度）。</summary>
        void OnSpawn(DataBullet bullet);

        /// <summary>每帧调用，驱动子弹运动。</summary>
        void Move(DataBullet bullet, float delta);
    }
}
