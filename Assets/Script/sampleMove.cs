using System;
using UnityEngine;

namespace Script
{
    public class sampleMove : MonoBehaviour
    {
        public float horizontalinput;//水平参数
        public float Verticalinput;//垂直参数
        float speed=10.0f;//声明一个参数，没有规定
        private void Update()
        {
            horizontalinput = Input.GetAxis("Horizontal");
            //AD方向控制
            Verticalinput = Input.GetAxis("Vertical");
 
            if (horizontalinput!=0&&Verticalinput!=0)
            {
                horizontalinput = horizontalinput * 0.6f;
                Verticalinput = Verticalinput * 0.6f;
            }
            //WS方向控制
            this.transform.Translate(Vector3.right * horizontalinput * Time.deltaTime * speed);
            this.transform.Translate(Vector3.forward*  Verticalinput * Time.deltaTime * speed);

            if (Input.GetKey(KeyCode.Q))
            {
                transform.Translate(Vector3.up * Time.deltaTime * speed);
            }
            else if (Input.GetKey(KeyCode.E))
            {
                transform.Translate(Vector3.up * Time.deltaTime * -speed);
            }
        }
    }
}