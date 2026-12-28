using UnityEngine;
using BehaviorTree;
using Unity.Mathematics;
using Random = UnityEngine.Random;

namespace Script.Map
{
    public class CockroachAIMove : Node
    {
        private Rigidbody rbody;
        private Transform _transform;
        private float moveSpeed;

        private Quaternion newQuaternion;
        private Quaternion oldQuaternion;
        private Vector3 oldNormal;
        private bool isrotated = false;
        private int layerMask = 1 << 7;
        
        private float _waitTime;
        private float _waitRotateCounter;
        private float _RotatedCounter;
        private float _waitCounter = 0;
        private bool _waiting = false;
        
        public CockroachAIMove(Transform transform, float speed, float waitTime)
        {
            _transform = transform;
            moveSpeed = speed;
            _waitTime = waitTime;
        }

        public override NodeState Evaluate()
        {
            Ray ray = new Ray(_transform.position, _transform.forward);
            RaycastHit hitInfo = new RaycastHit();
            
            Debug.DrawRay(_transform.position, _transform.forward * 100);
            if (Physics.Raycast(ray, out hitInfo, 5, layerMask))
            {
                //Debug.Log(hitInfo.distance);
                if (hitInfo.distance <= 2)
                {
                    //Debug.DrawRay(hitInfo.point, hitInfo.normal * 10, Color.blue,1);
                    MyRotate(Vector3.Normalize(hitInfo.normal));
                }
            }
            
            Ray rightray = new Ray(_transform.position, _transform.right);
            RaycastHit righthitInfo = new RaycastHit();
            
            Debug.DrawRay(_transform.position, _transform.right * 3);
            if (Physics.Raycast(rightray, out righthitInfo, 3, layerMask))
            {
                //Debug.Log(hitInfo.distance);
                if (righthitInfo.distance <= 1)
                {
                    //Debug.DrawRay(righthitInfo.point, righthitInfo.normal * 10, Color.magenta,1);
                    MyRotate(Vector3.Normalize(righthitInfo.normal));
                }
            }
            
            Ray leftray = new Ray(_transform.position, _transform.right);
            RaycastHit lefthitInfo = new RaycastHit();
            
            Debug.DrawRay(_transform.position, -_transform.right * 3);
            if (Physics.Raycast(leftray, out lefthitInfo, 3, layerMask))
            {
                //Debug.Log(hitInfo.distance);
                if (lefthitInfo.distance <= 1)
                {
                    //Debug.DrawRay(lefthitInfo.point, lefthitInfo.normal * 10, Color.magenta,1);
                    MyRotate(Vector3.Normalize(lefthitInfo.normal));
                }
            }
            
            
            if (_RotatedCounter >= 0.5)
            {
                isrotated = false;
            }else
                _RotatedCounter += Time.deltaTime;
            
            _waitRotateCounter += Time.deltaTime;
            if (_waiting)
            {
                _waitCounter += Time.deltaTime;
                if (_waitCounter >= _waitTime)
                {
                    _waiting = false;
                    _waitCounter = 0;
                }
            }
            else
            {
                MyRotate();
            }
            
            _transform.rotation = Quaternion.Lerp(_transform.rotation, newQuaternion, Time.deltaTime * 5 * moveSpeed);

            _transform.position += _transform.forward * moveSpeed / 60;
            
            state = NodeState.RUNNING;
            return state;
        }
        
        private void MyRotate()
        {
            _waiting = true;
            Vector3 newForward = new Vector3();
            newForward = new Vector3(0,Random.Range(0,360),0);
            newQuaternion = Quaternion.Euler(newForward);
            //_transform.rotation = newQuaternion;
            //_transform.eulerAngles = Vector3.Lerp(_transform.eulerAngles, newForward, Time.deltaTime * 50);
            //rbody.velocity = _transform.forward * moveSpeed;
            isrotated = false;
        }
    
        private void MyRotate(Vector3 runawaydiraction)
        {
            _waiting = true;
            
            if (_waitRotateCounter >= 0.5 / moveSpeed)
            {
                _RotatedCounter = 0;
                if (isrotated)
                {
                    _waitRotateCounter = 0;
                    runawaydiraction = Vector3.Normalize(runawaydiraction);
                    Vector3 newForward = new Vector3();
                    newForward = new Vector3(runawaydiraction.x,0,runawaydiraction.z);
                    Debug.DrawRay(_transform.position, newForward * 100,Color.red,1);
                    Debug.DrawRay(_transform.position, oldNormal * 100,Color.blue,1);
                    newQuaternion = Quaternion.LookRotation(newForward);
                    float randomAngle = Vector3.Angle(newForward, oldNormal);
                    //Debug.Log("isrotated :: newForward = " + newForward + "------old normal" + oldNormal);
                    if (oldNormal.x>=0 && newForward.x>=0)
                    {
                        if (oldNormal.z >= newForward.z)
                        {
                            newQuaternion *= Quaternion.AngleAxis(Random.Range(-randomAngle*3/4,-randomAngle/4), Vector3.up);
                        }else if (oldNormal.z < newForward.z)
                        {
                            newQuaternion *= Quaternion.AngleAxis(Random.Range(randomAngle/4,randomAngle*3/4), Vector3.up);
                        }
                    }
                    else if (oldNormal.x<=0 && newForward.x<=0)
                    {
                        if (oldNormal.z <= newForward.z)
                        {
                            newQuaternion *= Quaternion.AngleAxis(Random.Range(-randomAngle*3/4,-randomAngle/4), Vector3.up);
                        }else if (oldNormal.z > newForward.z)
                        {
                            newQuaternion *= Quaternion.AngleAxis(Random.Range(randomAngle/4,randomAngle*3/4), Vector3.up);
                        }
                    }else if (oldNormal.z<=0 && newForward.z<=0)
                    {
                        if (oldNormal.x >= newForward.x)
                        {
                            newQuaternion *= Quaternion.AngleAxis(Random.Range(-randomAngle*3/4,-randomAngle/4), Vector3.up);
                        }else if (oldNormal.x < newForward.x)
                        {
                            newQuaternion *= Quaternion.AngleAxis(Random.Range(randomAngle/4,randomAngle*3/4), Vector3.up);
                        }
                    }else if (oldNormal.z>=0 && newForward.z>=0)    
                    {
                        if (oldNormal.x <= newForward.x)
                        {
                            newQuaternion *= Quaternion.AngleAxis(Random.Range(-randomAngle*3/4,-randomAngle/4), Vector3.up);
                        }else if (oldNormal.x > newForward.x)
                        {
                            newQuaternion *= Quaternion.AngleAxis(Random.Range(randomAngle/4,randomAngle*3/4), Vector3.up);
                        }
                    }
                    //_transform.rotation = newQuaternion * qRandom;
                    //rbody.velocity = _transform.forward * moveSpeed;
                    oldQuaternion = _transform.rotation;
                    oldNormal = runawaydiraction;
                    isrotated = true;
                }
                else
                {
                    
                    //Debug.Log("not   rotated");
                    //Debug.DrawRay(_transform.position, _transform.forward * 100,Color.green,1);
                    _waitRotateCounter = 0;
                    runawaydiraction = Vector3.Normalize(runawaydiraction);
                    Vector3 newForward = new Vector3();
                    newForward = new Vector3(runawaydiraction.x,0,runawaydiraction.z);
                    newQuaternion = Quaternion.LookRotation(newForward);
                    newQuaternion *= Quaternion.AngleAxis(Random.Range(-60,60), Vector3.up);
                    //_transform.rotation = newQuaternion * qRandom;
                    //rbody.velocity = _transform.forward * moveSpeed;
                    oldQuaternion = _transform.rotation;
                    oldNormal = runawaydiraction;
                    isrotated = true;
                }
            }
        }
    }
}