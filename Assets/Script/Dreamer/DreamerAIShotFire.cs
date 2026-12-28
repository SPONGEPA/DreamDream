using BehaviorTree;
using Script.Charactor;
using UnityEngine;

namespace Script.Dreamer
{
    public class DreamerAIShotFire:Node
    {
        private Transform _transform;
        private float _sanMax = 100;
        private string m_Bullet_Path = "Prefab/Bullet/TrackingBullet";
        private int _bulletNum = 4;
        private int _fireAngel = 360;
        private float _fireRate = 0.7f;
        private float timeCounter = 0;
        private float fireTimeCounter = 0;
        
        private float startFireTime = 1;
        private float duration = 2.8f;
        public DreamerAIShotFire(Transform transform, float sanMax)
        {
            _sanMax = sanMax;
            _transform = transform;
        }
        
        public override NodeState Evaluate()
        {
            if (timeCounter > duration || (float)GetData("skillTimeCounter") < startFireTime || (float)GetData("skillTimeCounter") > startFireTime+duration)
            {
                timeCounter = 0;
                state = NodeState.SUCCESS;
                return state;
            }
            timeCounter += Time.deltaTime;
            fireTimeCounter += Time.deltaTime;
            if (fireTimeCounter > _fireRate)
            {
                fireTimeCounter = 0;

                IBullet bullet = Resources.Load<IBullet>(m_Bullet_Path);
                if (bullet == null || !DreamDreamGame.Instance.Initialized)
                {
                    state = NodeState.RUNNING;
                    return state;
                }

                for (int i = 0; i < _bulletNum; i++)
                {
                    //tempDir += new Vector3(0, fireAngle / (bulletNum-1) * i - fireAngle / 2, 0);
                    IBullet newBullet = DreamDreamGame.Instance.CreateBullet(bullet, _transform.position, _transform.rotation,
                        DreamDreamGame.Instance.GetBulletName(bullet), 
                        0);
                    if (newBullet == null)
                    {
                        break;
                    }

                    newBullet.transform.Rotate(Vector3.up, _fireAngel / (_bulletNum-1) * i - _fireAngel / 2);
                    //newBullet.gameObject.GetComponent<Rigidbody>().velocity = tempDir.normalized * bullet.GetSpeed();
                    Rigidbody rigidbody = newBullet.GetComponent<Rigidbody>();
                    if (rigidbody != null)
                    {
                        rigidbody.velocity = newBullet.transform.forward * bullet.GetSpeed();
                    }
                }
            }

            //if (timeCounter > 3)
            //{
            //    parent.parent.SetData("sanCurrent", _sanMax);
            //    DreamDreamGame.Instance.SetSan_UI((float)(GetData("sanCurrent")));
            //    timeCounter = 0;
            //    state = NodeState.FAILURE;
            //    return state;
            //}

            state = NodeState.RUNNING;
            return state;
        }
    }
}