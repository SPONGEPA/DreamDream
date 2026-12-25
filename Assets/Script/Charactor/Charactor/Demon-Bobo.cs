using UnityEngine;

namespace Script.Charactor.Charactor
{
    public class Demon_Bobo : ICharacter
    {
        Demon_Bobo()
        {
            this.name = "bobo";
            this.m_Race = 2;
        }
        public override void Attack()
        {
            WeaponAttack();
        }

        public override void Skill()
        {
            transform.position += Vector3.forward * 50;
        }

        public override void EffectiveAttack(ICharacter Target)
        {
        }

        public override void UnderAttack()
        {
            
        }

        public override void DamageModifiers()
        {
            
        }

        protected override void Destroy()
        {
            Destroy(gameObject);
        }

        protected override void Die()
        {
            throw new System.NotImplementedException();
        }
    }
}