using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

internal class TestRenderFeature : ScriptableRendererFeature
{
    public Material _material;
        
    private TestPass _testPass;
        
    public override void Create()
    {
        if (_material== null)
        {
            Debug.LogError("material can't be null");
        }

        _testPass=new TestPass (_material);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        renderer.EnqueuePass(_testPass);
    }
}

