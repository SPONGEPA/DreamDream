using System.Collections;
using System.Collections.Generic;
using shader;
using UnityEngine;

[ExecuteInEditMode]
public class EdgeDetection : PostEffectsBase
{
    public Shader EdgeDetectShader = null;
    
    public Material edgeDetectMaterial = null;

    public Material material
    {
        get
        {
            edgeDetectMaterial = CheckshaderAndCreateMaterial(EdgeDetectShader, edgeDetectMaterial);
            return edgeDetectMaterial;
        }
    }
    
    [Range(0, 1)] public float edgesOnly;
    
    public Color edgeColor = Color.black;
    
    public Color backgroundColor = Color.black;
    private void Execute(RenderTexture source, RenderTexture destination) {
        if (material != null)
        {
            material.SetFloat("_EdgeOnly", edgesOnly);
            material.SetColor("_EdgeColor", edgeColor);
            Graphics.Blit(source, destination, material);
        }else
            Graphics.Blit(source, destination);
        
    }
}
