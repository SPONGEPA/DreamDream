
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
 
public class TestTrail : MonoBehaviour
{
    TrailRenderer trail;
    public Material mat1;
    public Material mat2;
    void Start()
    {
        trail = GetComponent<TrailRenderer>();
        trail.sharedMaterial = mat1;
    }
}
