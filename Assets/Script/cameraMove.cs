using System;
using UnityEngine;

namespace Script
{
    public class cameraMove : MonoBehaviour
    {
        public float angleChange = 1;

        private void Update()
        {
            if (Input.GetKey(KeyCode.I))
            {
                float w = angleChange * Time.deltaTime;
                Quaternion rotation = new Quaternion(0, 0, 1, w);
                transform.rotation *= rotation;
            }
            else if (Input.GetKey(KeyCode.K))
            {
                float w = angleChange * Time.deltaTime;
                Quaternion rotation = new Quaternion(0, 0, -1, w);
                transform.rotation *= rotation;
            }else if (Input.GetKey(KeyCode.J))
            {
                float w = angleChange * Time.deltaTime;
                Quaternion rotation = new Quaternion(1, 0, 0, w);
                transform.rotation *= rotation;
            }else if (Input.GetKey(KeyCode.L))
            {
                float w = angleChange * Time.deltaTime;
                Quaternion rotation = new Quaternion(-1, 0, 0, w);
                transform.rotation *= rotation;
            }
        }
    }
}