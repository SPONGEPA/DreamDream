using Script.Charactor;
using Unity.VisualScripting;
using UnityEngine;

namespace Script.IManager
{
    public class DamageSystem:IGameSystem
    {
        public DamageSystem(DreamDreamGame DDGame) : base(DDGame)
        {
        }
        
        public void Initialize(){}
        public void Release(){}
        public void Update(){}
  
        public int Damage(HPElement victim, HPElement Source, int damage) //如果无法造成伤害返回0，如果可以造成伤害返回大于等于1的造成伤害值
        {
            int actualDamage = damage;
            if (CanBeDamaged(victim, Source))
            {
                if (victim.TryGetComponent<ICharacter>(out ICharacter victimCharacter))
                {
                    actualDamage = victimCharacter.SetHP(-damage);

                    if (actualDamage >= 1)
                    {
                        return actualDamage;
                    }
                    return 1;
                }
                actualDamage = victim.TakeDamage(Source, damage);
                //Debug.Log(Source + "打了" + victim + damage + "血");

                if (actualDamage >= 1)
                {
                    return actualDamage;
                }
                return 1;
            }
            //Debug.Log(victim+"不能被打");
            
            return 0;
        }
        
        public bool CanBeDamaged(HPElement victim, HPElement Source)
        {
            bool canBeDamaged = DreamDreamGame.Instance.GetBelong(victim) != DreamDreamGame.Instance.GetBelong(Source);
            
            return canBeDamaged;
            //return victim.GetBelong() != Source.GetBelong();
        }
    }
}