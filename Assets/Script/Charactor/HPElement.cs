using UnityEngine;

namespace Script.Charactor
{
    public abstract class HPElement : MonoBehaviour
    {
        [SerializeField]protected int m_HP;//生命值
        [SerializeField]protected int m_Belong;//归属

        public int GetHP()
        {
            return m_HP;
        }
        
        public virtual int SetHP(int value) // 返回修改后的生命值
        {
            m_HP += value;
            if (m_HP <= 0)
            {
                Destroy();
            }
            return m_HP;
        }

        /// <summary>
        /// 受到一次伤害。相比 <see cref="SetHP"/> 多带了「伤害来源」，
        /// 让需要方向信息的受击者（如多米诺骨牌的双向平衡值）能算出命中角度。
        ///
        /// 默认行为与旧逻辑完全一致：扣血。只有需要方向的子类才需要重写。
        /// 由 <c>DamageSystem.Damage</c> 统一调用，是所有伤害的唯一入口。
        /// </summary>
        /// <param name="source">伤害来源（通常是子弹）</param>
        /// <param name="damage">伤害值（正数）</param>
        /// <returns>与 SetHP 一致的返回值语义</returns>
        public virtual int TakeDamage(HPElement source, int damage)
        {
            return SetHP(-damage);
        }

        protected abstract void Destroy();
        protected abstract void Die();
        
        public int GetBelong()
        {
            return m_Belong;
        }

        public virtual void SetBelong(int newBelong)
        {
            m_Belong = newBelong;
        }
    }
}