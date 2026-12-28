// Outline.cs
// QuickOutline
//
// Created by Chris Nolet on 3/30/18.
// Copyright © 2018 Chris Nolet. All rights reserved.
//
 
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
 
[DisallowMultipleComponent]
 
public class Outline_Simple : MonoBehaviour {
private static HashSet<Mesh> registeredMeshes = new HashSet<Mesh>();
 
[SerializeField, HideInInspector]
private List<Mesh> bakeKeys = new List<Mesh>();
 
[Serializable]
private class ListVector3
{
public List<Vector3> data;
}
 
[SerializeField, HideInInspector]
private List<ListVector3> bakeValues = new List<ListVector3>();
 
///实现方法决定不需要保存原始信息
 
private void Start()
{
//Change gameobject layer
//ChangeLayer("OutLine");
 
// Retrieve or generate smooth normals
LoadSmoothNormals();
}
 
void ChangeLayer(String layerName )
{
Transform[] children = gameObject.GetComponentsInChildren<Transform>();
if(children != null)
{
foreach(Transform child in children)
{
//Debug.Log("child is " + child.name);
child.gameObject.layer = LayerMask.NameToLayer(layerName);
}
}
}
 
void LoadSmoothNormals()
{
 
// Retrieve or generate smooth normals
foreach (var meshFilter in GetComponentsInChildren<MeshFilter>())
{
if (meshFilter.sharedMesh == null)
{
continue;
}
 
// Skip if smooth normals have already been adopted
if (!registeredMeshes.Add(meshFilter.sharedMesh))
{
continue;
}
 
if (!meshFilter.sharedMesh.isReadable)
{
continue;
}
 
// Retrieve or generate smooth normals
var index = bakeKeys.IndexOf(meshFilter.sharedMesh);
var smoothNormals = ( index >= 0 ) ? bakeValues[index].data : SmoothNormals(meshFilter.sharedMesh);
 
// Store smooth normals in UV3
meshFilter.sharedMesh.SetUVs(3, smoothNormals);
}
 
// Clear UV3 on skinned mesh renderers
foreach (var skinnedMeshRenderer in GetComponentsInChildren<SkinnedMeshRenderer>())
{
if (registeredMeshes.Add(skinnedMeshRenderer.sharedMesh))
{
skinnedMeshRenderer.sharedMesh.uv4 = new Vector2[skinnedMeshRenderer.sharedMesh.vertexCount];
}
}
}
 
public static List<Vector3> SmoothNormals(Mesh mesh)
{
 
// Group vertices by location
var groups = mesh.vertices.Select((vertex, index) => new KeyValuePair<Vector3, int>(vertex, index)).GroupBy(pair => pair.Key);
 
// Copy normals to a new list
var smoothNormals = new List<Vector3>(mesh.normals);
 
// Average normals for grouped vertices
foreach (var group in groups)
{
 
// Skip single vertices
if (group.Count() == 1)
{
continue;
}
 
// Calculate the average normal
var smoothNormal = Vector3.zero;
 
foreach (var pair in group)
{
smoothNormal += mesh.normals[pair.Value];
}
 
smoothNormal.Normalize();
 
// Assign smooth normal to each vertex
foreach (var pair in group)
{
smoothNormals[pair.Value] = smoothNormal;
}
}
 
return smoothNormals;
}
 
}