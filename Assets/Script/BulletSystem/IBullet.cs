using System;
using Script.IManager;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Serialization;

namespace Script.Charactor
{
    public abstract class IBullet : HPElement
    {
        public Rigidbody m_Rigidbody;
        [FormerlySerializedAs("m_GameObject")] [SerializeField]protected BulletGameObject m_BulletGameObject = null; //显示的unity模型
        protected GameObject tempGameObject = null;
        protected AudioSource m_Audio = null;//音频
        [SerializeField]protected GameObject bullet_TPrefab = null;//子弹拖尾预制体
        protected GameObject Trail = null;
        [SerializeField]protected GameObject bullet_ExplosionPrefab = null;//子弹爆炸预制体
        
        protected IWeapon m_BulletOwner = null; //子弹拥有者
        
        [SerializeField]protected int m_Atk;//伤害
        [SerializeField]protected float m_Speed;//速度
        [SerializeField]protected int m_CollisionNum;//碰撞次数
        protected int m_CurrentCollisionNum = 0;

        public void SetOwner(IWeapon weapon)
        {
            m_BulletOwner = weapon;
        }

        protected virtual void OnEnable()
        {
            // 空安全：数据驱动子弹在模型加载完成前 m_BulletGameObject 可能为 null（例如工厂建模板阶段），
            // 此时跳过表现体实例化，等 Configure/子类补齐后再由后续 OnEnable 处理。
            if (tempGameObject == null && m_BulletGameObject != null)
            {
                tempGameObject = m_BulletGameObject.CreateVisual(transform);
            }

            //m_BulletGameObject.GetBulletGameObject();

            if (tempGameObject != null)
            {
                tempGameObject.SetActive(true);
            }

            //m_GameObject.gameObject.SetActive(true);
            //Trail = Instantiate(bullet_TPrefab, transform);
            m_CurrentCollisionNum = 0;
        }

        protected virtual void OnDisable()
        {
            DreamDreamGame.Active?.ForgetBullet(this);
            //Destroy(tempGameObject);
            if (tempGameObject != null)
            {
                tempGameObject.SetActive(false);
            }
            //tempGameObject = null;
        }

        protected void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled) return;
            if (other.TryGetComponent(out Script.Map.Cockroach bug))
            {
                bug.TryHit(this);
                return;
            }
            // 结算后子弹系统已被 Release，飞在半空的子弹这一帧仍会撞人。
            // 没有池可回收，直接自行熄火，避免整条伤害链空引用。
            if (DreamDreamGame.Active == null)
            {
                gameObject.SetActive(false);
                return;
            }

            //if (m_CurrentCollisionNum != 0)
            //{
                if (m_BulletGameObject != null)
                {
                    m_BulletGameObject.m_OnCollisionEnter(other);
                }
            //}
            
            if (other.gameObject.TryGetComponent<HPElement>(out HPElement victim))
            {
                if (DreamDreamGame.Instance.Damage(victim, this, m_Atk) == 0)
                {
                    //reflect(other);
                }else// if (victim.TryGetComponent(out ICharacter character))
                {
                    DreamDreamGame.Instance.DestroyBullet(this, GetBulletName());
                }
            }else if (other.gameObject.tag == "wall")
            {
                reflect(other);
            }
            else
            {
                reflect(other);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!isActiveAndEnabled) return;
            if (collision.gameObject.TryGetComponent(out Script.Map.Cockroach bug))
            {
                bug.TryHit(this);
                return;
            }
            if (DreamDreamGame.Active == null)
            {
                gameObject.SetActive(false);
                return;
            }

            if (m_CurrentCollisionNum != 0 && m_BulletGameObject != null)
            {
                m_BulletGameObject.m_OnCollisionEnter(collision);
            }
            
            //GameObject ExplosionEffect = Instantiate(Resources.Load("Prefab/Bullet/bullet_ExplosionPrefab")).GameObject();
            //ExplosionEffect.transform.position = gameObject.transform.position;
            //Destroy(ExplosionEffect,2);
            if (collision.gameObject.TryGetComponent<HPElement>(out HPElement victim))
            {
                if (DreamDreamGame.Instance.Damage(victim, this, m_Atk) == 0)
                {
                    reflect(collision);
                }else if (victim.TryGetComponent(out ICharacter character))
                {
                    DreamDreamGame.Instance.DestroyBullet(this, GetBulletName());
                }
            }else if (collision.gameObject.tag == "wall")
            {
                reflect(collision);
            }
            else
            {
                reflect(collision);
            }
        }

        public void reflect(Collision collision)
        {
            m_CurrentCollisionNum++;
            if (m_CollisionNum < m_CurrentCollisionNum)
            {
                DreamDreamGame.Instance.DestroyBullet(this, GetBulletName());
            }
            else
            {
                Vector3 normal = collision.contacts[0].normal.normalized;
                Vector3 indirction = transform.forward.normalized;
                if (Vector3.Angle(normal,indirction)<90)
                {
                    indirction = -indirction;
                }
                Vector3 result = Vector3.Reflect(indirction, normal).normalized;
                ApplyReflectDirection(result);
            }
        }
        
        public void reflect(Collider other)
        {
            m_CurrentCollisionNum++;
            if (m_CollisionNum < m_CurrentCollisionNum)
            {
                DreamDreamGame.Instance.DestroyBullet(this, GetBulletName());
            }
            else
            {
                Vector3 normal = new Vector3();
                //Vector3 hitpoint = other.bounds.ClosestPoint(transform.position);
                Ray ray = new Ray(transform.position - transform.forward.normalized * 1, transform.forward.normalized);
                RaycastHit hitInfo;
                if (Physics.Raycast(ray, out hitInfo, 2, layerMask:1 << 7))
                {
                    Debug.DrawRay(hitInfo.point, hitInfo.normal * 100, Color.red,1);
                    normal = hitInfo.normal;
                }
                Vector3 indirction = transform.forward.normalized;
                if (Vector3.Angle(normal,indirction)<90)
                {
                    indirction = -indirction;
                }
                Vector3 result = Vector3.Reflect(indirction, normal).normalized;
                ApplyReflectDirection(result);
            }
        }

        /// <summary>
        /// 应用反弹后的朝向与速度。射线没打中时法线为零向量，
        /// 此时 result 也是零向量，直接赋给 transform.forward 会让 Unity 报
        /// "Look rotation viewing vector is zero"，因此退化为直接回收子弹。
        /// </summary>
        /// <param name="result">反弹后的单位方向</param>
        private void ApplyReflectDirection(Vector3 result)
        {
            if (result.sqrMagnitude < 0.0001f)
            {
                DreamDreamGame.Instance.DestroyBullet(this, GetBulletName());
                return;
            }

            transform.forward = result;
            if (m_Rigidbody == null)
            {
                m_Rigidbody = GetComponent<Rigidbody>();
            }

            if (m_Rigidbody != null)
            {
                m_Rigidbody.velocity = result * m_Speed;
            }
        }

        public override void SetBelong(int newBelong)
        {
            m_Belong = newBelong;
            // 空安全：表现体尚未实例化时跳过表现相关设置（数值/伤害不受影响）。
            if (tempGameObject != null && tempGameObject.TryGetComponent(out BulletGameObject bulletGameObject))
            {
                bulletGameObject.SetBelong(m_Belong);
                bulletGameObject.DistinguishBulletGameObject();
            }

            Renderer renderer = transform.GetComponent<Renderer>();
            if (renderer == null || !renderer.enabled)
            {
                return;
            }

            Material[] materials = renderer.materials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (i == m_Belong)
                {
                    materials[i].SetFloat("_Alpha", 1);
                }
                else
                {
                    materials[i].SetFloat("_Alpha", 0);
                }
            }
        }
        
        public float GetSpeed()
        {
            return m_Speed;
        }

        public abstract string GetBulletName();

        //public GameObject[] GetBulletGameObjects()
        //{
        //    return new[] { m_GameObject, bullet_TPrefab, bullet_ExplosionPrefab };
        //}
        
        //public GameObject[] SetBulletGameObjects(GameObject new_gameObject, GameObject new_bullet_TPrefab, GameObject new_bullet_ExplosionPrefab)
        //{
        //    if (m_GameObject == null)
        //    {
        //        Destroy(m_GameObject);
        //    }else
        //    {
        //        m_GameObject = new_gameObject;
        //    }
        //    
        //    if (new_bullet_TPrefab == null)
        //    {
        //        Destroy(Trail);
        //    }else
        //    {
        //        bullet_TPrefab = new_bullet_TPrefab;
        //    }
        //    
        //    if (bullet_ExplosionPrefab == null)
        //    {
        //        Destroy(bullet_ExplosionPrefab);
        //    }else
        //    {
        //        bullet_ExplosionPrefab = new_bullet_ExplosionPrefab;
        //    }
        //    return new[] { m_GameObject, bullet_TPrefab, bullet_ExplosionPrefab };
        //}
//
        //public void bulletInstantiate()
        //{
        //    if (bullet_TPrefab != null)
        //    {
        //        Trail = Instantiate(bullet_TPrefab, transform);
        //        Trail.transform.position = transform.position;
        //    }
        //}

        public BulletGameObject GetBulletGameObject()
        {
            return m_BulletGameObject;
        }
        
        public BulletGameObject SetBulletGameObject(BulletGameObject new_gameObject)
        {
            if (new_gameObject != null)
            {
                m_BulletGameObject = new_gameObject;
            }
            return m_BulletGameObject;
        }
        
        public void bulletInstantiate()
        {
            if (m_BulletGameObject != null)
            {
                Instantiate(m_BulletGameObject, transform);
            }
        }
        
        public abstract void Move();

        protected override void Destroy()
        {
            DreamDreamGame.Instance.DestroyBullet(this, GetBulletName());
        }
    }
}