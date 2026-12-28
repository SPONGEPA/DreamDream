using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Script.Charactor
{
    /// <summary>
    /// 弹幕发射器基类。
    /// 负责统一的发射流程：延时(Delay) -> 以 fireRate 的频率发射 waveNum 波子弹。
    /// 子类只需实现 <see cref="Init"/>（配置形状/参数）和 <see cref="FireWave"/>（每一波如何布子弹）。
    /// 参考 BulletSystem 的调用约定：通过 DreamDreamGame.Instance.CreateBullet 从对象池取子弹，
    /// 并按子弹自身速度设置刚体速度。
    /// </summary>
    public abstract class ISpawner : MonoBehaviour
    {
        [Header("子弹")]
        [SerializeField]
        protected IBullet bulletPrefab;             // 弹幕预制体
        [SerializeField]
        protected int belong = 0;                   // 归属阵营（用于伤害判定/显示）

        [Header("发射数量与波次")]
        [SerializeField]
        protected int numberOfBullets = 10;         // 一波里发射的弹幕数量
        [SerializeField]
        protected int waveNum = 1;                  // 一共发射几波

        [Header("发射节奏")]
        [SerializeField] protected float fireRate = 1f;   // 发射频率（每秒几波）
        [SerializeField] protected float Delay = 0f;      // 首次发射延时（秒）
        [SerializeField] protected bool autoStart = true; // 是否在 Start 时自动开火
        [SerializeField] protected bool loop = false;     // 全部波次发射完毕后是否循环

        [Header("独立测试模式")]
        [Tooltip("勾选后直接 Instantiate 子弹预制体，不经过 DreamDreamGame/MapSystem/BulletPool，" +
                 "可在空场景快速预览弹幕。未勾选时若检测到战斗管线未初始化也会自动回退到该模式。")]
        [SerializeField] protected bool standaloneTest = false;
        [Tooltip("独立测试模式下子弹的自动销毁时间（秒），<=0 表示不自动销毁")]
        [SerializeField] protected float testBulletLifetime = 5f;

        [Header("发射方向 / 旋转")]
        public Vector3[] directions;                // 发射方向数组（子类可选使用）
        [SerializeField] protected float baseAngle = 0f;    // 基础旋转角（绕 Y 轴）
        [SerializeField] protected float spinPerWave = 0f;  // 每波额外旋转角，可做螺旋效果
        [SerializeField] protected float radius = 0f;       // 出生点相对发射器的半径偏移

        protected Coroutine m_SpawnRoutine;
        protected bool m_IsSpawning;

        /// <summary>全部波次发射完成后回调（不循环时触发）。</summary>
        public Action OnFinished;

        private void Awake()
        {
            Init();
        }

        protected virtual void Start()
        {
            if (autoStart)
            {
                BeginSpawn();
            }
        }

        /// <summary>初始化子弹发射器：设置发射形状、波数、频率等属性。</summary>
        protected abstract void Init();

        /// <summary>
        /// 发射一波子弹，waveIndex 为当前波次序号（从 0 开始）。
        /// 子类在这里计算每颗子弹的位置与方向并调用 <see cref="SpawnBullet"/>。
        /// </summary>
        protected abstract void FireWave(int waveIndex);

        /// <summary>开始发射（可外部调用，例如武器/AI 触发）。</summary>
        public void BeginSpawn()
        {
            if (m_IsSpawning)
            {
                return;
            }
            m_SpawnRoutine = StartCoroutine(SpawnRoutine());
        }

        /// <summary>停止发射。</summary>
        public void StopSpawn()
        {
            if (m_SpawnRoutine != null)
            {
                StopCoroutine(m_SpawnRoutine);
                m_SpawnRoutine = null;
            }
            m_IsSpawning = false;
        }

        protected virtual IEnumerator SpawnRoutine()
        {
            m_IsSpawning = true;

            if (Delay > 0f)
            {
                yield return new WaitForSeconds(Delay);
            }

            float interval = fireRate > 0f ? 1f / fireRate : 0f;

            do
            {
                for (int wave = 0; wave < waveNum; wave++)
                {
                    FireWave(wave);
                    if (interval > 0f)
                    {
                        yield return new WaitForSeconds(interval);
                    }
                    else
                    {
                        yield return null;
                    }
                }
            } while (loop && m_IsSpawning);

            m_IsSpawning = false;
            m_SpawnRoutine = null;
            OnFinished?.Invoke();
        }

        /// <summary>
        /// 从对象池取出一颗子弹，放到指定位置并朝向指定方向，按子弹速度赋予刚体速度。
        /// 使用发射器自身的 bulletPrefab / belong。
        /// </summary>
        protected IBullet SpawnBullet(Vector3 position, Vector3 direction)
        {
            return SpawnBulletWith(bulletPrefab, position, direction, -1f, belong);
        }

        /// <summary>
        /// 通用发射：可指定任意子弹预制体、速度与归属。speed &lt;= 0 时使用子弹预制体自身速度。
        /// 数据驱动的 PatternSpawner 会用到这个重载。
        /// </summary>
        protected IBullet SpawnBulletWith(IBullet prefab, Vector3 position, Vector3 direction, float speed, int bulletBelong)
        {
            if (prefab == null)
            {
                Debug.LogWarning($"[{name}] Spawner 没有配置 bulletPrefab，跳过发射。");
                return null;
            }

            Quaternion rotation = direction.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(direction.normalized)
                : Quaternion.identity;

            // 战斗管线未初始化，或手动勾选测试模式时，走独立测试分支。
            bool useGamePipeline = !standaloneTest && DreamDreamGame.Instance.Initialized;

            IBullet bullet;
            if (useGamePipeline)
            {
                string bulletName = DreamDreamGame.Instance.GetBulletName(prefab);
                bullet = DreamDreamGame.Instance.CreateBullet(prefab, position, rotation, bulletName, bulletBelong);
            }
            else
            {
                // 独立测试：直接实例化预制体，仅用于可视化预览，不做归属/伤害/回收处理。
                bullet = Instantiate(prefab, position, rotation);
                if (bullet != null && testBulletLifetime > 0f)
                {
                    Destroy(bullet.gameObject, testBulletLifetime);
                }
            }

            if (bullet == null)
            {
                return null;
            }

            float finalSpeed = speed > 0f ? speed : prefab.GetSpeed();
            Rigidbody rb = bullet.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.velocity = bullet.transform.forward * finalSpeed;
            }
            return bullet;
        }

        /// <summary>发射器当前的世界出生点（考虑 radius 偏移前的基准点）。</summary>
        protected Vector3 GetOriginPosition()
        {
            return transform.position;
        }
    }
}
