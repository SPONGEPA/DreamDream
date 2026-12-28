using System.Collections.Generic;
using Script.Charactor;
using UnityEngine;

namespace Script.Dreamer
{
    public class IDreamer : HPElement
    {
        public enum BossState//将所有状态一一列出来
        {
            FireBall,
            FirePillar,
            Dash,
            Idle,
            BeHit,
            Death,
        }
        
        BossState state;
        public float skillTime = 5;
        public  float sanMax;
        public float sanDecreaseSpeed;
        [SerializeField]
        private  float sanCurrent;
        public  float SanCurrent
        {
            get { return sanCurrent; }
            set
            {
                sanCurrent = value;
                if (sanCurrent <= 0)
                {
                    //NUCFireEvent.Fire();
                    //FireManager.NUCFire();
                    CancelInvoke("SetSan");
                    InvokeRepeating("ReSetSan",0,Time.deltaTime);
                    InvokeRepeating("SetSan",skillTime,Time.deltaTime);
                    //SanCurrent = 100;
                }
            }
        }

        public int favorMax;
        [SerializeField]
        private int favorCurrent;

        public int FavorCurrent
        {
            get { return favorCurrent; }
            set
            {
                favorCurrent = value;
                if (favorCurrent <= 0 || favorCurrent >= 100)
                {
                    //GameOverEvent.GameOver(onTriggerObjects[0].gameObject);
                }
            }
        }
        private Rigidbody rbody;
        
        private List<Collider> onTriggerObjects = new List<Collider>();

        private void Awake()
        {
            state=BossState.Idle;
            SanCurrent = 100;
            favorMax = 100;
            FavorCurrent = 50;
            rbody = GetComponent<Rigidbody>();
            InvokeRepeating("SetFavor",0,1);
            InvokeRepeating("SetSan",0,Time.deltaTime);
        }

        private void Update()
        {
            switch (state) 
            {
                case BossState.FireBall: 
                {
                    //FireBallSkill();
                    break;
                }
                case BossState.FirePillar: 
                {
                    //FirePillarSkill();
                    
                    break;
                }
                case BossState.Dash: 
                {
                    //DashSkill();
                    break;
                }
                case BossState.Idle: 
                {
                    //IdleProccess();
                    break;
                }
                case BossState.BeHit: 
                {
                    //BeHitProccess();
                    break;
                }
                case BossState.Death: 
                {
                    //DeathProccess();
                    break;
                }
            }
            
            //SetSan();
        }

        private void OnTriggerEnter(Collider col)
        {
            if (col.tag == "Player")
            {
                onTriggerObjects.Add(col);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.tag == "Player")
            {
                onTriggerObjects.Remove(other);
            }
        }

        private void SetSan()
        {
            if (onTriggerObjects.Count >= 1)
            {
                //SanCurrent++;
                SanCurrent = Mathf.Lerp(SanCurrent, SanCurrent-sanDecreaseSpeed, (float)Time.deltaTime);
                DreamDreamGame.Instance.SetSan_UI(sanCurrent);
            }
        }
        
        private void ReSetSan()
        {
            
            //SanCurrent++;
            SanCurrent = Mathf.Lerp(SanCurrent, sanMax + 10, (float)Time.deltaTime);
            DreamDreamGame.Instance.SetSan_UI(sanCurrent);
            if (SanCurrent>=sanMax)
            {
                CancelInvoke("ReSetSan");
            }
            
        }

        public float GetSan()
        {
            return SanCurrent;
        }

        private void SetFavor()
        {
            if (onTriggerObjects.Count == 1)
            {
                switch (DreamDreamGame.Instance.GetBelong(onTriggerObjects[0].GetComponent<HPElement>()))
                {
                    case 1: FavorCurrent--;break;
                    case 2: FavorCurrent++;
                        break;
                }
            }
        }
        
        public int GetFavor()
        {
            return favorCurrent;
        }

        private void OnGameOver()
        {
            //onTriggerObjects.Clear();
            //onTriggerObjects.Free();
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