using System;
using UnityEngine;

namespace Script
{
    public class biodTest : MonoBehaviour
    {
        public float numPoints;
        public float _radius;
        public float _viewRadius;
        
        public float _riskRadius = 1;
        
        public float _moveTogetherRadius = 5;
        public float speed;
        public Transform target;
        private Vector3[] _rayDirctions;
        private int layerMaskWall = 1 << 7;
        
        private int layerMaskBullet = 1 << 8;
        [Range(0,1)]public float turnFraction = 0.005f;

        [Range(-2,2)]public float pow;

        public int highlight = 2;

        private void Awake()
        {
            _rayDirctions = new Vector3[(int)(numPoints * 5/6)];
            for (int i = 0; i < _rayDirctions.Length; i++)
            {
                float t = i / (numPoints - 1f);
                float inclination = Mathf.Acos(1 - 2 * t);
                float azimuth = 2 * Mathf.PI * turnFraction * i;

                float x = Mathf.Sin(inclination) * Mathf.Cos(azimuth);
                float y = Mathf.Sin(inclination) * Mathf.Sin(azimuth);
                float z = Mathf.Cos(inclination);
                _rayDirctions[i] = Vector3.Normalize(new Vector3(x, y, z));
            }
            
            //InvokeRepeating("FindDirction", 0, 0.2f);
        }

        private void Update()
        {
            Quaternion targetDir;
            targetDir = Quaternion.LookRotation(target.position - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetDir, Time.deltaTime * speed/2);
            Quaternion moveTogetherDir = Quaternion.LookRotation(MoveTogether());
            //transform.rotation = Quaternion.Slerp(transform.rotation, moveTogetherDir, Time.deltaTime * speed);
            Quaternion runAwayDir = Quaternion.LookRotation(RunAway());
            transform.rotation = Quaternion.Slerp(transform.rotation, runAwayDir, Time.deltaTime * speed);
            //transform.forward = FindDirction();
            Quaternion runAwayFromWall = Quaternion.LookRotation(FindDirction());
            transform.rotation = Quaternion.Slerp(transform.rotation, runAwayFromWall, Time.deltaTime * speed);
            transform.position += transform.forward * speed / 60;
        }


        Vector3 FindDirction()
        {
            Vector3 bestDir = transform.forward;
            float furthestDst = 0;
            RaycastHit hit;
            for (int i = 0; i < _rayDirctions.Length; i++)
            {
                Vector3 dir = transform.TransformDirection(_rayDirctions[i]);
                if (Physics.SphereCast(transform.position, _radius, dir,out hit, _viewRadius, layerMaskWall))   
                {
                    //Debug.DrawRay(transform.position, dir * 5, Color.red, 1);
                    if (hit.distance > furthestDst)
                    {
                        bestDir = dir;
                        furthestDst = hit.distance;
                        //Debug.DrawRay(transform.position, dir * 5, Color.green, 1);
                    }
                }
                else
                {
                    //transform.forward = dir;
                    return dir;
                }
            }
            //transform.forward = bestDir;
            return bestDir;
        }

        Vector3 RunAway()
        {
            Vector3 dir = transform.forward;
            Debug.DrawRay(transform.position, dir * 5, Color.green, 1);
            RaycastHit hit;
            if (Physics.SphereCast(transform.position, _riskRadius, dir,out hit, _riskRadius, layerMaskBullet))
            {
                Debug.Log(hit.transform.name);
                Debug.DrawRay(transform.position, -transform.position + hit.transform.position, Color.gray, 1);
                Vector3 runAwayDir = Vector3.Normalize(transform.position - hit.transform.position);
                Debug.DrawRay(transform.position, runAwayDir * 5, Color.blue, 1);
                runAwayDir += dir;
                Debug.DrawRay(transform.position, runAwayDir * 5, Color.red, 1);
                return Vector3.Normalize(runAwayDir);
            }
            else
            {
                return dir;
            }
        }
        
        Vector3 MoveTogether()
        {
            Vector3 dir = transform.forward;
            RaycastHit[] hits;
            hits = Physics.SphereCastAll(transform.position, _moveTogetherRadius, dir, 0, layerMaskBullet);

            Vector3[] postions = new Vector3[hits.Length];
            Vector3[] postionsFuture = new Vector3[hits.Length];
            Vector3 averagePostion = transform.position;
            Vector3 averagePostionFuture = transform.position + transform.forward * speed * Time.deltaTime / 60;
            
            for (int i = 0; i < hits.Length; i++)
            {
                averagePostion += hits[i].transform.position;
                averagePostionFuture += hits[i].transform.position + hits[i].transform.forward * speed * Time.deltaTime / 60;
            }

            averagePostion = averagePostion / (hits.Length + 1); 
            averagePostionFuture = averagePostionFuture / (hits.Length + 1);
            Vector3 averageDir = averagePostionFuture - averagePostion;
            return Vector3.Normalize(averageDir);
        }
    }
}