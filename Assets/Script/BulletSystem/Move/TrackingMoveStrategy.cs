using UnityEngine;

namespace Script.Charactor.Bullet
{
    /// <summary>
    /// 追踪运动策略：每帧朝最近的异阵营目标转向并前进。
    /// 逻辑等价于旧的 TrackingBullet，但改为无状态策略：
    /// 追踪目标缓存在 <see cref="DataBullet.TrackTarget"/> 上，策略本身可被所有追踪弹共用。
    /// </summary>
    public class TrackingMoveStrategy : IBulletMoveStrategy
    {
        public void OnSpawn(DataBullet bullet)
        {
            bullet.TrackTarget = FindEnemy(bullet);
        }

        public void Move(DataBullet bullet, float delta)
        {
            GameObject target = bullet.TrackTarget;

            // 目标丢失（被销毁/回池）时重新寻找一次。
            if (target == null || !target.activeInHierarchy)
            {
                target = FindEnemy(bullet);
                bullet.TrackTarget = target;
            }

            if (target == null)
            {
                return;
            }

            Transform self = bullet.transform;
            Rigidbody rb = bullet.GetRigidbody();
            float speed = bullet.GetSpeed();
            float trackPower = bullet.GetConfig() != null ? bullet.GetConfig().trackPower : 1f;

            Vector3 direction = target.transform.position - self.position;
            float distance = direction.magnitude;
            if (distance < 0.0001f)
            {
                return;
            }

            self.forward = Vector3.Slerp(self.forward, direction, trackPower / distance);
            if (rb != null)
            {
                rb.velocity = self.forward * speed;
            }
        }

        private GameObject FindEnemy(DataBullet bullet)
        {
            GameObject result = null;
            int belong = bullet.GetBelong();
            foreach (ICharacter character in DreamDreamGame.Instance.GetCharacters())
            {
                if (character == null)
                {
                    continue;
                }

                if (DreamDreamGame.Instance.GetBelong(character) != belong)
                {
                    result = character.gameObject;
                }
            }

            return result;
        }
    }
}
