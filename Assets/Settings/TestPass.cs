using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal class TestPass : ScriptableRenderPass
{
    ProfilingSampler m_ProfilingSampler = new ProfilingSampler("Outline5_edge");
    const string m_ProfilerTag = "Test Pass";
    private Material material;
    RTHandle m_CameraColorTarget;

    public TestPass (Material material)
    {
        this.material = material;
        renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        // 设置Pass插入的位置
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        var camera = renderingData.cameraData.camera;
        if (camera.cameraType != CameraType.Game)
            return;
        
        if (material == null)
            return;
        
        //var camera = renderingData.cameraData.camera;

        CommandBuffer cmd = CommandBufferPool.Get(m_ProfilerTag);

        using (new ProfilingScope(cmd, m_ProfilingSampler))
        {
            Blitter.BlitCameraTexture(cmd, m_CameraColorTarget, m_CameraColorTarget, material, 0);
        }    
        
        ////以下为绘制全屏四边面的代码
        //    
        //    
        //cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
        //cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, material);
        //cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
        
        context.ExecuteCommandBuffer(cmd);

        CommandBufferPool.Release(cmd);
    }
}

