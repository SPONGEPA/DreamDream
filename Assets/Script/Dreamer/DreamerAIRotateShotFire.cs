using BehaviorTree;
using Script.Charactor;
using UnityEngine;

namespace Script.Dreamer
{
    public class DreamerAIRotateShotFire:Node
    {
        private Transform _transform;
        private float _sanMax = 100;
        private string m_Bullet_Path = "Prefab/Bullet/NormalBullet";
        private int _bulletNum = 9;
        private int _fireAngel = 360;
        private float _fireRate = 0.5f;
        private float timeCounter = 0;
        private float fireTimeCounter = 0;
        
        private float startFireTime = 2;
        private float duration = 4;
        
        private int fireNum = 0;
        public DreamerAIRotateShotFire(Transform transform, float sanMax)
        {
            _sanMax = sanMax;
            _transform = transform;
        }
        
        public override NodeState Evaluate()
        {
            if (timeCounter > duration || (float)GetData("skillTimeCounter") < startFireTime || (float)GetData("skillTimeCounter") > duration+startFireTime)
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

                //Debug.Log(DreamDreamGame.Instance);
                if (_bulletNum == 1)
                {
                    IBullet newBullet = DreamDreamGame.Instance.CreateBullet(bullet, _transform.position, _transform.rotation,
                        DreamDreamGame.Instance.GetBulletName(bullet), 
                        0);
                    if (newBullet != null)
                    {
                        newBullet.transform.Rotate(Vector3.up, 180);
                        //newBullet.gameObject.GetComponent<Rigidbody>().velocity = tempDir.normalized * bullet.GetSpeed();
                        SetVelocity(newBullet, bullet.GetSpeed());
                    }
                }
                else
                {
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

                        newBullet.transform.Rotate(Vector3.up, _fireAngel / (_bulletNum-1) * i - _fireAngel / 2 + fireNum * 15);
                        //newBullet.gameObject.GetComponent<Rigidbody>().velocity = tempDir.normalized * bullet.GetSpeed();
                        SetVelocity(newBullet, bullet.GetSpeed());
                    }
                }

                fireNum++;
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

        /// <summary>给子弹刚体设置初速度，缺少刚体时静默跳过。</summary>
        /// <param name="bullet">刚生成的子弹</param>
        /// <param name="speed">子弹速度</param>
        private static void SetVelocity(IBullet bullet, float speed)
        {
            Rigidbody rigidbody = bullet.GetComponent<Rigidbody>();
            if (rigidbody != null)
            {
                rigidbody.velocity = bullet.transform.forward * speed;
            }
        }
    }
}