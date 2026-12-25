using System;
using Script.Charactor;
using Script.Charactor.Bullet;
using UnityEngine;

namespace Script.IManager
{
    public class BulletSystem : IGameSystem
    {
        public BulletSystem(DreamDreamGame DDGame) : base(DDGame)
        {
            Initialize();
        }

        public IBullet CreateBullet(IBullet tmp, Vector3 postion, Quaternion quaternion, string bulletName, int belong)
        {
            // 战斗结束后 BulletPool.GameOverAction 会把 poolInstance 置 null，
            // 此时残留的 AI/发射器仍可能调进来，这里直接放弃发射而不是抛空引用。
            if (BulletPool.poolInstance == null || tmp == null)
            {
                return null;
            }

            IBullet bullet = BulletPool.poolInstance.Get(tmp, postion, quaternion, bulletName, belong);
            DreamDreamGame.Instance.OnBulletSpawned(bullet);
            return bullet;
        }

        /// <summary>
        /// 数据驱动：按子弹配置创建子弹。工厂负责准备模板，对象池负责实例化/复用，
        /// 配置随模板拷贝到实例，无需外部持有子弹预制体引用。
        /// </summary>
        public IBullet CreateBulletByConfig(BulletConfig config, Vector3 position, Quaternion rotation, int belong)
        {
            if (config == null || BulletPool.poolInstance == null)
            {
                return null;
            }

            DataBullet template = BulletFactory.GetTemplate(config);
            if (template == null)
            {
                return null;
            }

            IBullet bullet = BulletPool.poolInstance.Get(template, position, rotation, config.bulletName, belong);
            // 复用的实例可能来自不同配置的历史，这里再确保应用当前配置。
            if (bullet is DataBullet dataBullet)
            {
                dataBullet.Configure(config);
            }

            DreamDreamGame.Instance.OnBulletSpawned(bullet);
            return bullet;
        }

        public void DestroyBullet(IBullet bullet, string bulletName)
        {
            if (BulletPool.poolInstance == null || bullet == null)
            {
                return;
            }

            BulletPool.poolInstance.Remove(bullet, bulletName);
        }

        public BulletGameObject GetBulletGameObject(IBullet bullet)
        {
            return bullet != null ? bullet.GetBulletGameObject() : null;
        }

        public string GetBulletName(IBullet bullet)
        {
            return bullet != null ? bullet.GetBulletName() : "";
        }
        
        public BulletGameObject SetBulletGameObject(IBullet bullet, BulletGameObject new_gameObject)
        {
            if (bullet == null)
            {
                return null;
            }

            bullet.SetBulletGameObject(new_gameObject);
            return bullet.GetBulletGameObject();
        }
//
        //public void bulletInstantiate(IBullet bullet)
        //{
        //    bullet.bulletInstantiate();
        //}
        
        public override string ToString()
        {
            return $"This is BULLETSYSTEM!!";
        }
    }
}