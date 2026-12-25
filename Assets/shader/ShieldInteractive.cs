using System;
using UnityEngine;

public class ShieldInteractive : MonoBehaviour
{
    public Material _material;
    public float scanSpeed = 2f;//
    public float stopDis = 2f;
    public static int MaxHit = 10; //最大受打击数 超过后循环覆盖 暂定为4了，需要更多可以自己改
    private Vector4[] hitPos = new Vector4[MaxHit];
    private float[] hitDis = new float[MaxHit];
    private float currentInteractNum = 0;
    private int currentIndex = 0;//当前受击点索引

    private void Awake()
    {
        _material.SetFloat("_MaxHit",MaxHit);
        //_material = this.gameObject.GetComponent<Material>();
    }

    private void Update()
    {
        //if (Input.GetMouseButtonDown(0))
        //{
        //    Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        //    RaycastHit hit;
        //    Physics.Raycast(ray, out hit);
        //    if (1 == 1)
        //    {
        //        hitPos[currentIndex%MaxHit] = hit.point;
        //        hitDis[currentIndex%MaxHit] = 0.01f;
        //        Debug.Log("interactpoint=" + hitPos);
        //        currentIndex++;
//
        //    }
//
        //    _material.SetVectorArray("_InteractPoint",hitPos);
        //    //_material.SetFloatArray("_Distance",hitDis);
        //}
        _material.SetFloatArray("hitDis",hitDis);
        for (int i = 0; i < MaxHit; i++)
        {
            if (hitDis[i] != 0)
            {
                //如果点数据不为0 开始递增距离
                hitDis[i] += 1.0f * scanSpeed * Time.deltaTime;
            }

            if (hitDis[i] >= stopDis && hitDis[i] < 90)
            {
                hitDis[i] = 9999;//大于消失距离后归零
                
                //currentInteractNum--;
                //currentIndex--;
                //_material.SetFloat("_currentInteractNum",currentInteractNum);
                //Debug.Log("消失计数"+currentInteractNum);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        //Ray ray = new Ray(other.transform.position, other.transform.forward.normalized);
        //RaycastHit hitInfo;
        //if (Physics.Raycast(ray, out hitInfo))
        //{
        //    hitPos[currentIndex%MaxHit] = hitInfo.point;
        //    hitDis[currentIndex%MaxHit] = 0.01f;
        //    currentIndex++;
        //    currentInteractNum++;
        //    _material.SetFloatArray("hitDis",hitDis);
        //    _material.SetFloat("_currentInteractNum",currentInteractNum);
        //    _material.SetVectorArray("_InteractPoint",hitPos);
        //}
        
        hitPos[currentIndex%MaxHit] = other.transform.position;
        hitDis[currentIndex%MaxHit] = 0.01f;
        currentIndex++;
        //if (currentInteractNum<MaxHit)
        //{
        //    currentInteractNum++;
        //    _material.SetFloat("_currentInteractNum",currentInteractNum);
        //    Debug.Log("击中计数"+currentInteractNum);
        //}
        _material.SetFloatArray("hitDis",hitDis);
        _material.SetVectorArray("_InteractPoint",hitPos);
        //hitPos[currentIndex%MaxHit] = other.bounds.ClosestPoint(transform.position);
    }

    private void OnCollisionEnter(Collision other)
    {
        hitPos[currentIndex%MaxHit] = other.contacts[0].point;
        hitDis[currentIndex%MaxHit] = 0.01f;
        currentIndex++;
        currentInteractNum++;
        _material.SetFloatArray("hitDis",hitDis);
        _material.SetFloat("_currentInteractNum",currentInteractNum);
        _material.SetVectorArray("_InteractPoint",hitPos);
        //_material.SetVector("_InteractPoint", other.contacts[0].point);
        //_material.SetFloat("_Toggle", 1);//使用toggle控制是否输入顶点有效
    }

    //public void triggerEnter(Vector3 point)
    //{
    //    hitPos[currentIndex%MaxHit] = point;
    //    hitDis[currentIndex%MaxHit] = 0.01f;
    //    currentIndex++;
    //    currentInteractNum++;
    //    _material.SetFloatArray("hitDis",hitDis);
    //    _material.SetFloat("_currentInteractNum",currentInteractNum);
    //    _material.SetVectorArray("_InteractPoint",hitPos);
    //}
    private void OnCollisionExit(Collision other)
    {
        //_material.SetFloat("_Toggle", 0);
    }
}