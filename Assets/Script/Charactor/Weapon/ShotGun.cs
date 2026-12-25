using Script.IManager;
using UnityEngine;
using UnityEngine.PlayerLoop;

namespace Script.Charactor
{
    public class ShotGun : IWeapon
    {
        [SerializeField] [Range(2,20)] private int bulletNum = 3;

        [SerializeField] private float fireAngle = 60;
        //攻击
        public override void Fire()
        {
            if (m_FireTime > m_FireRate)
            {
                IBullet bullet = GetBullet();
                Vector3 newDir = GetDir();
                Vector3 tempDir = newDir;
                //Debug.Log(DreamDreamGame.Instance);
                for (int i = 0; i < bulletNum; i++)
                {
                    //tempDir += new Vector3(0, fireAngle / (bulletNum-1) * i - fireAngle / 2, 0);
                    IBullet newBullet = DreamDreamGame.Instance.CreateBullet(bullet, GetMuzzle().position, Quaternion.LookRotation(tempDir),
                        DreamDreamGame.Instance.GetBulletName(bullet), 
                        DreamDreamGame.Instance.GetBelong(m_WeaponOwner));
                    newBullet.transform.Rotate(Vector3.up, fireAngle / (bulletNum-1) * i - fireAngle / 2);
                    //newBullet.gameObject.GetComponent<Rigidbody>().velocity = tempDir.normalized * bullet.GetSpeed();
                    newBullet.gameObject.GetComponent<Rigidbody>().velocity = newBullet.transform.forward * bullet.GetSpeed();
                }

                m_FireTime = 0;
            }
            else
            {
                //m_FireTime += Time.deltaTime;
            }
        }
        
    }
}