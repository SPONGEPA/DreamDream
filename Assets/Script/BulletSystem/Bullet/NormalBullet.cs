using System;
using Unity.VisualScripting;
using UnityEngine;

namespace Script.Charactor.Bullet
{
    public class NormalBullet : IBullet
    {
        private void Awake()
        {
            m_Rigidbody = transform.GetComponent<Rigidbody>();
            //m_Rigidbody.velocity = transform.forward * m_Speed;
        }

        public override string GetBulletName()
        {
            return "NormalBullet";
        }

        public override void Move()
        {
        }

        protected override void Die()
        {
            throw new NotImplementedException();
        }
    }
}