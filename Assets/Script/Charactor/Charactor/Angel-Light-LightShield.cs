using System;
using Unity.VisualScripting;
using UnityEngine;

namespace Script.Charactor.Charactor
{
    public class Angel_Light_LightShield : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent(out IBullet bullet))
            {
                if (DreamDreamGame.Instance.GetBelong(bullet) != 
                    DreamDreamGame.Instance.GetBelong(transform.parent.GetComponent<HPElement>()))
                {
                    DreamDreamGame.Instance.DestroyBullet(bullet, DreamDreamGame.Instance.GetBulletName(bullet));
                }
            }
        }
    }
}