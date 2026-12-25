using System;
using UnityEngine;

namespace Script
{
    public class mathtest : MonoBehaviour
    {
        public float numPoints;
        public float _radius;
        public float _viewRadius;
        private float distanceFormWall = 1;
        
        public float _riskRadius = 1;
        private float closestDst = 1;
        
        public float _moveTogetherRadius = 5;
        public float speed;
        public Transform target;
        private Vector3[] _rayDirctions;
        private int layerMaskWall = 1 << 7;
        
        private int layerMaskBullet = 1 << 8;
        [Range(0,1)]public float turnFraction = 0.005f;

        [Range(-2,2)]public float pow;

        public int highlight = 2;
        [InspectorName("是否跟随")]
        public bool flowFlag = true;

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
            if (flowFlag)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, targetDir, Time.deltaTime * speed * 0.5f);
            }
            Quaternion moveTogetherDir = Quaternion.LookRotation(MoveTogether());
            transform.rotation = Quaternion.Slerp(transform.rotation, moveTogetherDir, Time.deltaTime * speed * 0.2f);
            if (RunAway() != Vector3.zero)
            {
                Quaternion runAwayDir = Quaternion.LookRotation(RunAway());
                transform.rotation = Quaternion.Slerp(transform.rotation, runAwayDir, Time.deltaTime * speed * closestDst);
            }
            //transform.position += transform.forward * speed / 100 * (1 - closestDst);
            //transform.forward = FindDirction();
            
            Quaternion runAwayFromWall = Quaternion.LookRotation(FindDirction());
            transform.rotation = Quaternion.Slerp(transform.rotation, runAwayFromWall, Time.deltaTime * speed*50);
            transform.position += transform.forward * speed / 60;
        }

        private void OnDrawGizmos()
        {
            for (int i = 0; i < numPoints; i++)
            {
                //float dst = Mathf.Pow(i / (numPoints - 1f), pow);
                //float angle = 2 * Mathf.PI * turnFraction * i;
//
                //float x = dst * Mathf.Cos(angle);
                //float y = dst * Mathf.Sin(angle);
                
                float t = i / (numPoints - 1f);
                float inclination = Mathf.Acos(1 - 2 * t);
                float azimuth = 2 * Mathf.PI * turnFraction * i;

                float x = Mathf.Sin(inclination) * Mathf.Cos(azimuth);
                float y = Mathf.Sin(inclination) * Mathf.Sin(azimuth);
                float z = Mathf.Cos(inclination);

                //if (i % highlight == 0)
                //{
                //    Gizmos.color = Color.red;
                //}
                //else
                //{
                //    Gizmos.color = Color.white;
                //}
                
                Gizmos.DrawSphere(new Vector3(x, y, z), 0.01f);
            }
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
            RaycastHit[] hits;
            hits = Physics.SphereCastAll(transform.position, _riskRadius, dir, 0, layerMaskBullet);
            
            Vector3 averagePostion = transform.position;
            
            for (int i = 0; i < hits.Length; i++)
            {
                averagePostion += hits[i].transform.position;
            }

            averagePostion /= hits.Length + 1;

            Vector3 runAwayDir = transform.position - averagePostion;
            closestDst = Vector3.Distance(transform.position, averagePostion);
            return Vector3.Normalize(runAwayDir);
            //RaycastHit hit;
            //if (Physics.SphereCast(transform.position, _riskRadius, dir,out hit, 0, layerMaskBullet))
            //{
            //    Vector3 runAwayDir = Vector3.Normalize(transform.position - hit.transform.position);
            //    closestDst = Mathf.Max(Vector3.Distance(transform.position, hit.transform.position), 0.01f);
            //    runAwayDir += dir;
            //    return Vector3.Normalize(runAwayDir);
            //}
            //else
            //{
            //    return dir;
            //}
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