using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SocialPlatforms;
using Random = UnityEngine.Random;

public class rotate : MonoBehaviour
{
    [SerializeField, Range(0, 10)]public float rotatespeed = 1f;

    public Vector3 newforward = new Vector3(0, 0, 0);
    public Rigidbody rbody;
    public Transform _transform;
    public Vector3 direction;
    public float moveSpeed;
    
    
    public float _waitTime = 1;
    public float _waitCounter = 0;
    private bool _waiting = false;
    // Start is called before the first frame update
    void Start()
    {
        _transform = transform;
        rbody = gameObject.GetComponent<Rigidbody>();
    }

    // Update is called once per frame
    void Update()
    {
        
        Ray ray = new Ray(transform.position, transform.forward);
        RaycastHit hitInfo = new RaycastHit();
        
        Debug.DrawRay(transform.position, transform.forward * 100);
        if (Physics.Raycast(ray, out hitInfo))
        {
            //Debug.Log(hitInfo.distance);
            if (hitInfo.distance <= 3)
            {
                Debug.DrawRay(hitInfo.point, hitInfo.normal * 100, Color.blue,1);
                move(Vector3.Normalize(hitInfo.normal));
            }
        }
        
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
            //move();
        }
        //transform.Rotate(0,rotatespeed,0);
    }

    private void OnTriggerEnter(Collider other)
    {
        //move(transform.position - other.bounds.ClosestPoint(transform.position));
    }

    private void move()
    {
        _waiting = true;
        Vector3 newForward = new Vector3();
        newForward = new Vector3(0,Random.Range(0,360),0);
        transform.eulerAngles = newForward;
        rbody.velocity = _transform.forward * moveSpeed;
    }
    
    private void move(Vector3 runawaydiraction)
    {
        _waiting = true;
        runawaydiraction = Vector3.Normalize(runawaydiraction);
        Vector3 newForward = new Vector3();
        newForward = new Vector3(runawaydiraction.x,0,runawaydiraction.z);
        Quaternion quaternion = Quaternion.LookRotation(newForward);
        Quaternion qRandom = Quaternion.AngleAxis(Random.Range(-60,60), Vector3.up);
        transform.rotation = quaternion * qRandom;
        rbody.velocity = _transform.forward * moveSpeed;
    }
}
