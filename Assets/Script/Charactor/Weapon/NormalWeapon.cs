using Script.IManager;
using UnityEngine;
using UnityEngine.PlayerLoop;

namespace Script.Charactor
{
    public class NormalWeapon : IWeapon
    {
        //攻击
        public override void Fire()
        {
            if (m_FireTime > m_FireRate)
            {
                IBullet bullet = GetBullet();
                
                //Debug.Log(DreamDreamGame.Instance);
                IBullet newBullet = DreamDreamGame.Instance.CreateBullet(bullet, GetMuzzle().position, Quaternion.LookRotation(GetDir()),
                    DreamDreamGame.Instance.GetBulletName(bullet), 
                    DreamDreamGame.Instance.GetBelong(m_WeaponOwner));
                //GameObject newBullet = Instantiate(bullet.gameObject, GetMuzzle().position, Quaternion.LookRotation(GetDir()));
            
                //newBullet.gameObject.SetActive(true);
            
                newBullet.gameObject.GetComponent<Rigidbody>().velocity = GetDir() * bullet.GetSpeed();

                m_FireTime = 0;
            }
            else
            {
                //m_FireTime += Time.deltaTime;
            }
        }
        
    }
}