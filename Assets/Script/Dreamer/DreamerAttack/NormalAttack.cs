using System;
using Script.Charactor;
using UnityEngine;

namespace Script.Dreamer.DreamerAttack
{
    public class NormalAttack : HPElement
    {
        public int m_Atk = 10;
        private void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.TryGetComponent<HPElement>(out HPElement victim))
            {
                if (DreamDreamGame.Instance.Damage(victim, this, m_Atk) == 0)
                {
                    //reflect(other);
                }
            }
        }

        protected override void Destroy()
        {
            // 攻击线被打光血时直接回收整个特效，避免抛 NotImplementedException 中断伤害流程。
            UnityEngine.Object.Destroy(gameObject);
        }

        protected override void Die()
        {
        }
    }
}