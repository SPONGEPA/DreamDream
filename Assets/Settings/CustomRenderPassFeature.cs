using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class CustomRenderPassFeature : ScriptableRendererFeature
{
    public string name = "";
    //public Shader m_Shader;
    public Material m_Material = null;
    static RTHandle m_CameraColorTarget;
    
    class CustomRenderPass : ScriptableRenderPass
    {
        static string rt_name = "Ex";
        static int rt_ID = Shader.PropertyToID(rt_name);
        
        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            RenderTextureDescriptor renderTextureDescriptor =
                new RenderTextureDescriptor(2560, 1440, RenderTextureFormat.Default, 0);
            cmd.GetTemporaryRT(rt_ID, renderTextureDescriptor);
            
            ConfigureTarget(m_CameraColorTarget);
            ConfigureTarget(rt_ID);
            ConfigureClear(ClearFlag.Color, Color.black);
        }
        
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            CommandBuffer cmd = CommandBufferPool.Get("mycmd");
            //cmd.Blit(renderingData.cameraData.renderer.cameraColorTarget, rt_ID); 
            cmd.Blit(m_CameraColorTarget, rt_ID); 
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            cmd.Release();
        }

        // Cleanup any allocated resources that were created during the execution of this render pass.
        public override void OnCameraCleanup(CommandBuffer cmd)
        {
            cmd.ReleaseTemporaryRT(rt_ID);
        }
    }

    CustomRenderPass m_ScriptablePass;

    /// <inheritdoc/>
    public override void Create()
    {
        //m_Material = CoreUtils.CreateEngineMaterial(m_Shader);
        //m_RenderPass = new ColorBlitPass(m_Material);
        m_ScriptablePass = new CustomRenderPass();

        // Configures where the render pass should be injected.
        m_ScriptablePass.renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
    }

    // Here you can inject one or multiple render passes in the renderer.
    // This method is called when setting up the renderer once per-camera.
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        renderer.EnqueuePass(m_ScriptablePass);
    }

    public override void SetupRenderPasses(ScriptableRenderer renderer, in RenderingData renderingData)
    {
        m_CameraColorTarget = renderer.cameraColorTargetHandle;
        base.SetupRenderPasses(renderer, in renderingData);
    }
}


