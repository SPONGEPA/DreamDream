using System;
using Script.IManager;
using Unity.VisualScripting;
using UnityEngine;

namespace Script.Charactor
{
    public abstract class IWeapon : MonoBehaviour
    {
        protected GameObject m_GameObject = null; //显示的unity模型
        [SerializeField]protected ICharacter m_WeaponOwner = null; //武器拥有者
        

        [SerializeField]protected IBullet m_Bullet = null; //子弹
        protected string m_Bullet_Path = "Prefab/Bullet/NormalBullet";
        [SerializeField]protected Transform muzzle = null;//枪口
        [SerializeField]protected Transform target = null;//目标
        [SerializeField]protected float m_FireRate = 0.5f;
        [SerializeField]protected float m_FireTime = 0;
        protected int m_Belong;
        
        //发射特效
        protected float m_EffectDisplayTime = 0;
        protected ParticleSystem m_Particles;
        protected LineRenderer m_Line;
        protected AudioSource m_Audio;
        protected Light m_Light;

        //public void GetBulletSystem(BulletSystem bulletSystem)
        //{
        //    m_DDGame = bulletSystem;
        //}
        private void Awake()
        {
            //SetBullet();
        }

        private void Update()
        {
            m_FireTime += Time.deltaTime;
        }

        //显示枪口特效
        protected void ShowShootEffect()
        {
            if (m_Particles != null)
            {
                m_Particles.Stop();
                m_Particles.Play();
            }

            if (m_Light != null)
            {
                m_Light.enabled = true;
            }
        }
        
        //播放音效
        protected void ShowSoundEffect(string ClipName)
        {
            if (m_Audio == null)
            {
                return;
            }
        }
        
        //攻击
        public abstract void Fire();

        public void Release()
        {
            //throw new System.NotImplementedException();
        }

        public void SetOwner(ICharacter character)
        {
            m_WeaponOwner = character;
        }

        public void SetBulletPath(string path)
        {
            m_Bullet_Path = path;
        }

        public void SetBullet(IBullet newBullet)
        {
            //m_Bullet = transform.GetChild(0).GetComponent<IBullet>(); 
            //m_Bullet = Resources.Load(m_Bullet_Path).GetComponent<IBullet>();
            m_Bullet = newBullet;
        }

        public IBullet GetBullet()
        {
            return m_Bullet;
        }
        
        public Transform GetMuzzle()
        {
            return muzzle;
        }
        
        public Transform SetMuzzle(Transform newtransform)
        {
            muzzle = newtransform;
            return muzzle;
        }

        public void SetTarget(Vector3 aim)
        {
            target.position = aim;
        }

        public Vector3 GetDir()
        {
            if (target == null || muzzle == null)
            {
                return transform.forward;
            }

            Vector3 dir = new Vector3(target.position.x - muzzle.position.x, 0, target.position.z - muzzle.position.z);
            // 目标与枪口重合时退化为零向量，会让 Quaternion.LookRotation 报错，这里回退到武器朝向。
            return dir.sqrMagnitude < 0.0001f ? transform.forward : dir.normalized;
        }

        public float GetRate()
        {
            return m_FireRate;
        }
    }
}