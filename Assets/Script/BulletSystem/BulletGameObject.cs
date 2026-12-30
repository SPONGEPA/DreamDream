using Unity.VisualScripting;
using UnityEngine;

namespace Script.Charactor
{
    public class BulletGameObject : MonoBehaviour
    {
        protected AudioSource m_Audio = null;//音频
        [SerializeField]protected GameObject bullet_TPrefab = null;//子弹拖尾预制体
        protected GameObject Trail = null;
        [SerializeField]protected GameObject bullet_ExplosionPrefab = null;//子弹爆炸预制体
        protected GameObject ExplosionEffect = null;
        protected int m_belong = 0;

        [Tooltip("保持模型预制体的世界尺寸，不继承逻辑弹的缩放。")]
        public bool keepModelScale;
        [SerializeField] private MeshRenderer core;
        [SerializeField] private Material dangerMaterial;
        [SerializeField] private Material friendlyMaterial;

        internal GameObject CreateVisual(Transform owner)
        {
            if (!keepModelScale) return Instantiate(gameObject, owner.position, owner.rotation, owner);
            var visual = Instantiate(gameObject, owner.position, owner.rotation);
            visual.transform.SetParent(owner, true);
            return visual;
        }

        private DreamDreamGame _game;
        internal void ReturnVisual(bool silent)
        {
            if (!silent && isActiveAndEnabled && _game?.Initialized == true && bullet_ExplosionPrefab != null)
            {
                ExplosionEffect = Instantiate(bullet_ExplosionPrefab, transform.position, transform.rotation);
                Destroy(ExplosionEffect, 2f);
            }
            gameObject.SetActive(false);
        }

        protected void OnEnable()
        {
            _game = DreamDreamGame.Active;
            if (_game != null)
            {
                _game.gameOverDelegate -= onGameOver;
                _game.gameOverDelegate += onGameOver;
            }
            //m_belong = DreamDreamGame.Instance.GetBelong(transform.parent.GetComponent<HPElement>());
            if (Trail == null && bullet_TPrefab != null)
            {
                Trail = Instantiate(bullet_TPrefab, transform.position, transform.rotation, transform);
            }

            if (Trail == null)
            {
                return;
            }

            Trail.transform.position = transform.position;
            ClearTrail();
        }

        protected void OnDisable()
        {
            if (_game != null)
            {
                _game.gameOverDelegate -= onGameOver;
                _game = null;
            }

            if (Trail != null)
            {
                Trail.transform.position = new Vector3(99999, 0, 0);
                ClearTrail();
            }
            //Destroy(Trail);
            //Trail = null;
        }

        /// <summary>清空拖尾轨迹，缺少 TrailRenderer 时静默跳过。</summary>
        private void ClearTrail()
        {
            TrailRenderer trailRenderer = Trail != null ? Trail.GetComponent<TrailRenderer>() : null;
            if (trailRenderer != null)
            {
                trailRenderer.Clear();
            }
        }

        public void m_OnCollisionEnter(Collision collision)
        {
            //GameObject ExplosionEffect = Instantiate(Resources.Load("Prefab/Bullet/bullet_ExplosionPrefab")).GameObject();
            //GameObject ExplosionEffect = Instantiate(bullet_ExplosionPrefab).GameObject();
            //ExplosionEffect.transform.parent = gameObject.transform;
            //ExplosionEffect.transform.localPosition  = Vector3.zero;
            //Destroy(ExplosionEffect,2);
        }
        
        public void m_OnCollisionEnter(Collider collision)
        {
            //ExplosionEffect = Instantiate(bullet_ExplosionPrefab);
            //ExplosionEffect.transform.parent = gameObject.transform;
            //ExplosionEffect.transform.position  = transform.position;
            //Destroy(ExplosionEffect,2);
        }
        
        public GameObject GetBulletGameObject()
        {
            return gameObject;
        }

        public void DistinguishBulletGameObject()
        {
            if (core != null)
            {
                var local = _game?.LocalCharacter;
                bool friendly = local != null && m_belong != 0 && m_belong == local.GetBelong();
                core.sharedMaterial = friendly ? friendlyMaterial : dangerMaterial;
            }

            TrailRenderer trailRenderer = Trail != null ? Trail.GetComponent<TrailRenderer>() : null;
            if (trailRenderer == null)
            {
                return;
            }

            Material[] materials = trailRenderer.materials;
            //Debug.Log(" m_belong = " + m_belong + "matarials = " + materials[1] + "trail = " + Trail);
            // 拖尾材质槽按阵营排列（0=中立 1=天使 2=恶魔），材质不足时只处理已有的槽位。
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i].SetFloat("_AlphaClipThreshold", i == m_belong ? 0 : 3);
            }
        }

        public void SetBelong(int newBelong)
        {
            m_belong = newBelong;
        }

        /// <summary>
        /// 数据驱动：用配置里的路径覆盖本「实例」的拖尾/爆炸特效（不修改原预制体资产）。
        /// 传 null 表示保留模型自带的默认特效。应在实例被使用前调用。
        /// </summary>
        public void Setup(GameObject trailPrefab, GameObject explosionPrefab)
        {
            if (trailPrefab != null)
            {
                bullet_TPrefab = trailPrefab;
                // 若已按默认拖尾实例化过，则替换为新的。
                if (Trail != null)
                {
                    Destroy(Trail);
                    Trail = null;
                }

                Trail = Instantiate(bullet_TPrefab, transform.position, transform.rotation, transform);
                TrailRenderer trailRenderer = Trail.GetComponent<TrailRenderer>();
                if (trailRenderer != null)
                {
                    trailRenderer.Clear();
                }
            }

            if (explosionPrefab != null)
            {
                bullet_ExplosionPrefab = explosionPrefab;
            }
        }

        private void onGameOver()
        {
            Destroy(this);
            Destroy(ExplosionEffect);
            Destroy(Trail);
            ExplosionEffect = null;
            Trail = null;
        }
    }
}