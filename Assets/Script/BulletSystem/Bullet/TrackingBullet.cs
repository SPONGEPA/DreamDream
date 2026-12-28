using System;
using Unity.VisualScripting;
using UnityEngine;

namespace Script.Charactor.Bullet
{
    public class TrackingBullet : IBullet
    {
        [SerializeField] private GameObject target = null;
        [SerializeField] [Range(0,3)] private float trackPower;
        private Vector3 direction;
        private void Awake()
        {
            m_Rigidbody = transform.GetComponent<Rigidbody>();
            foreach (var character in DreamDreamGame.Instance.GetCharacters())
            {
                if (DreamDreamGame.Instance.GetBelong(character) != m_Belong)
                {
                    target = character.gameObject;
                }
            }
        }

        private void Update()
        {
            Move();
        }

        public override string GetBulletName()
        {
            return "TrackingBullet";
        }

        public override void Move()
        {
            if (target != null)
            {
                direction = target.transform.position - transform.position;
                transform.forward = Vector3.Slerp(transform.forward, direction, trackPower / Vector3.Distance(target.transform.position, transform.position));
                m_Rigidbody.velocity = transform.forward * m_Speed;
            }
        }

        protected override void Die()
        {
            throw new NotImplementedException();
        }
    }
}