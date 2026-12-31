using System.Collections.Generic;

namespace Script.Charactor.Bullet
{
    /// <summary>
    /// 运动策略工厂：把 <see cref="BulletMoveType"/> 映射到共享的 <see cref="IBulletMoveStrategy"/> 单例。
    /// 策略无状态，故全局各缓存一个实例即可。
    ///
    /// 新增一种运动方式：
    ///   1. 在 <see cref="BulletMoveType"/> 加枚举；
    ///   2. 写一个实现 <see cref="IBulletMoveStrategy"/> 的策略类；
    ///   3. 在下面 <see cref="_strategies"/> 注册。
    /// </summary>
    public static class BulletMoveStrategyFactory
    {
        private static readonly Dictionary<BulletMoveType, IBulletMoveStrategy> _strategies =
            new Dictionary<BulletMoveType, IBulletMoveStrategy>
            {
                { BulletMoveType.Straight, new StraightMoveStrategy() },
                { BulletMoveType.Tracking, new TrackingMoveStrategy() },
                { BulletMoveType.ParabolicRoll, new ParabolicRollStrategy() },
            };

        private static readonly IBulletMoveStrategy _fallback = new StraightMoveStrategy();

        /// <summary>取运动策略，未注册的类型回退到直线。</summary>
        public static IBulletMoveStrategy Get(BulletMoveType moveType)
        {
            return _strategies.TryGetValue(moveType, out IBulletMoveStrategy strategy) ? strategy : _fallback;
        }
    }
}
