using System.Collections;
using System.Collections.Generic;
using Script.Charactor;
using Script.Charactor.Bullet;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UIElements;

public class BulletPool : MonoBehaviour
{
    // 单例
    public static BulletPool poolInstance;

    // 池子要存储的物体
    public IBullet initBullet;
    // 内存区（队列）
    //public Queue<IBullet> bulletPool = new Queue<IBullet>();

    public Dictionary<string, Queue<IBullet>> bulletPools = new Dictionary<string, Queue<IBullet>>();
    // 池子的初始容量
    public int defaultCount = 0;
    // 池子的最大容量
    public int maxCount = 1000;

    private void Awake()
    {
        DreamDreamGame.Instance.gameOverDelegate += GameOverAction;
        poolInstance = this;
        // 池 key 不再硬编码：数据驱动子弹按 bulletName 在 Get/Remove 时自动注册（见 EnsurePool）。
        // 这里保留几个常用名的预注册仅为兼容旧的预制体子弹（NormalBullet/TrackingBullet 等）。
        EnsurePool("NormalBullet");
        EnsurePool("TrackingBullet");
        EnsurePool("Rebound1Bullet");
        EnsurePool("Rebound2Bullet");
        EnsurePool("Rebound3Bullet");
    }

    /// <summary>确保指定名字的子弹池存在（数据驱动子弹的池按需自动创建）。</summary>
    private void EnsurePool(string bulletName)
    {
        if (!bulletPools.ContainsKey(bulletName))
        {
            bulletPools.Add(bulletName, new Queue<IBullet>());
        }
    }

    // 对池子进行初始化（创建初始容量个数的物体）
    public void Init()
    {
        //if (initBullet != null)
        //{
        //    IBullet bullet;
        //    for (int i = 0; i < defaultCount; i++)
        //    {
        //        bullet = Instantiate(initBullet, this.transform).GetComponent<IBullet>();
        //        // 将生成的对象入队
        //        bulletPools["NormalBullet"].Enqueue(bullet);
        //        bullet.gameObject.SetActive(false);
        //    }
        //}
    }
    
    public override string ToString()
    {
        return $"This is bulletpool!!!";
    }

    // 从池子中取出物体
    public IBullet Get(IBullet tmp, Vector3 postion, Quaternion quaternion, string bulletName, int belong)
    {
        //IBullet tmp;
        if (bulletPools == null || tmp == null)
        {
            return null;
        }

        IBullet template = tmp;
        // 数据驱动子弹的池按需自动注册，避免 KeyNotFoundException。
        EnsurePool(bulletName);
        // 队列里可能残留被销毁的对象（如切场景），逐个丢弃直到取到可用的。
        while (bulletPools[bulletName].Count > 0 && tmp == template)
        {
            IBullet pooled = bulletPools[bulletName].Dequeue();
            if (pooled == null) continue;

            tmp = pooled;
            tmp.gameObject.transform.position = postion;
            tmp.gameObject.transform.rotation = quaternion;
            tmp.gameObject.SetActive(true);
        }

        // 如果池子中没有可复用的物体，直接新建一个物体
        if (tmp == template)
        {
            tmp = Instantiate(template.gameObject, postion, quaternion).GetComponent<IBullet>();
            // 模板可能是 inactive（数据驱动子弹的工厂模板），克隆后需显式激活以触发 OnEnable。
            tmp.gameObject.SetActive(true);
        }
        
        DreamDreamGame.Instance.SetBelong(tmp, belong);
        return tmp;
    }
    // 将物体回收进池子
    public void Remove(IBullet bullet, string bulletName)
    {
        if (bulletPools == null || bullet == null)
        {
            return;
        }

        EnsurePool(bulletName);
        var pool = bulletPools[bulletName];
        if (pool.Contains(bullet)) return;

        var visual = bullet.GetComponentInChildren<BulletGameObject>();
        if (visual != null) visual.ReturnVisual(false);
        bullet.gameObject.SetActive(false);
        if (pool.Count < maxCount) pool.Enqueue(bullet);
        else Destroy(bullet.gameObject);
    }

    public void GameOverAction()
    {
        // 通用清理：遍历所有池（含数据驱动子弹按需注册的池），不再硬编码名字。
        if (bulletPools != null)
        {
            foreach (KeyValuePair<string, Queue<IBullet>> pair in bulletPools)
            {
                pair.Value?.Clear();
            }

            bulletPools.Clear();
        }

        bulletPools = null;
        BulletFactory.Clear();
        poolInstance = null;
    }
}