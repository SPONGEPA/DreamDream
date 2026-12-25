using System;
using System.Collections;
using UnityEngine;

namespace Script.Charactor.Charactor
{
    public class Angel_Light : ICharacter
    {
        [SerializeField] private Light _lightGameObject;
        [SerializeField] private GameObject _ShieldGameObject;
        [SerializeField] private float lightSkillChangeTime;
        [SerializeField] private float lightSkillTime;
        [SerializeField] private float lightIntensityChangeSpeed;
        private bool lightSkillEnable = false;
        Angel_Light()
        {
            this.name = "light";
            this.m_Race = 1;
        }

        public override void Attack()
        {
            WeaponAttack();
        }

        public override void Skill()
        {
            if (_lightGameObject == null || _ShieldGameObject == null)
            {
                Debug.LogWarning("[Angel_Light] 技能资源未在预制体上配置，跳过技能释放。");
                return;
            }

            StartCoroutine(lightSkill());
        }

        IEnumerator lightSkill()
        {
            _ShieldGameObject.SetActive(true);
            _lightGameObject.gameObject.SetActive(true);
            InvokeRepeating("LightIntensityPlus",0,0.2f);
            yield return new WaitForSeconds(lightSkillChangeTime);
            CancelInvoke("LightIntensityPlus");
            
            yield return new WaitForSeconds(lightSkillTime);
            
            InvokeRepeating("LightIntensityDown",0,0.2f);
            yield return new WaitForSeconds(lightSkillChangeTime);
            CancelInvoke("LightIntensityDown");
            _lightGameObject.gameObject.SetActive(false);
            _ShieldGameObject.SetActive(false);
        }

        private void LightIntensityPlus()
        {
            _lightGameObject.intensity += lightIntensityChangeSpeed;
        }
        
        private void LightIntensityDown()
        {
            _lightGameObject.intensity -= lightIntensityChangeSpeed;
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
            throw new NotImplementedException();
        }
    }
}