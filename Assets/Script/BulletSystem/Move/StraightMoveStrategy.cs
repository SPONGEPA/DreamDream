using UnityEngine;

namespace Script.Charactor.Bullet
{
    /// <summary>
    /// 直线运动策略：靠生成时赋予的初速度直线飞行，每帧不做处理。
    /// 等价于旧的 NormalBullet.Move()（空实现）。
    /// </summary>
    public class StraightMoveStrategy : IBulletMoveStrategy
    {
        public void OnSpawn(DataBullet bullet)
        {
            // 初速度由发射方（武器/工厂）设置，这里无需处理。
        }

        public void Move(DataBullet bullet, float delta)
        {
            // 直线飞行，无需每帧干预。
        }
    }
}
