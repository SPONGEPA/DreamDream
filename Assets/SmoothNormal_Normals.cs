using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class SmoothNormal_Normals : MonoBehaviour
{
    // 覆盖顶点法线信息

    public string NewMeshPath = "Assets/SmoothNormalModel.asset";

#if UNITY_EDITOR
    private void Awake()
    {
        //return;


        Mesh mesh = new Mesh();

        if (GetComponent<MeshFilter>())
            mesh = GetComponent<MeshFilter>().sharedMesh;
        if (GetComponent<SkinnedMeshRenderer>())
            mesh = GetComponent<SkinnedMeshRenderer>().sharedMesh;

        Vector3[] smoothMeshNormals = new Vector3[mesh.normals.Length];

        for (int i = 0; i < smoothMeshNormals.Length; i++)  //24 * 3 = 72
        {
            Vector3 normal = Vector3.zero;

            for (int j = 0; j < smoothMeshNormals.Length; j++)
                if (mesh.vertices[j] == mesh.vertices[i])  //normalize(a + b + c)
                    normal += mesh.normals[j];

            normal.Normalize();

            smoothMeshNormals[i] = normal;
        }

        //Vector4[] srcMeshTangents = new Vector4[mesh.tangents.Length];
        //Debug.Log(srcMeshTangents.Length);
        //for (int i = 0; i < smoothMeshNormals.Length; i++)
        //{
        //    srcMeshTangents[i] = Vector4.zero;
        //    srcMeshTangents[i] = new Vector4(smoothMeshNormals[i].x, smoothMeshNormals[i].y, smoothMeshNormals[i].z, 1);
        //}

        //mesh.tangents = srcMeshTangents;



        //新建一个mesh，将之前mesh的所有信息copy过去
        Mesh newMesh = new Mesh();
        newMesh.vertices = mesh.vertices;
        newMesh.triangles = mesh.triangles;

        //newMesh.normals = mesh.normals;
        newMesh.normals = smoothMeshNormals;  //法线信息已经被平滑法线信息替换

        newMesh.tangents = mesh.tangents;
        newMesh.uv = mesh.uv;
        newMesh.uv2 = mesh.uv2;
        newMesh.uv3 = mesh.uv3;
        newMesh.uv4 = mesh.uv4;
        newMesh.uv5 = mesh.uv5;
        newMesh.uv6 = mesh.uv6;
        newMesh.uv7 = mesh.uv7;
        newMesh.uv8 = mesh.uv8;
        //将新模型的颜色赋值为计算好的颜色
        newMesh.colors = mesh.colors;
        newMesh.colors32 = mesh.colors32;
        newMesh.bounds = mesh.bounds;
        newMesh.indexFormat = mesh.indexFormat;
        newMesh.bindposes = mesh.bindposes;
        newMesh.boneWeights = mesh.boneWeights;
        //将新mesh保存为.asset文件，路径可以是"Assets/SmoothNormalModel.asset"                          
        AssetDatabase.CreateAsset(newMesh, NewMeshPath);
        AssetDatabase.SaveAssets();
        Debug.Log("Done");
    }
#endif
}