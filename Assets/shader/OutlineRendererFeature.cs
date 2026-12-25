using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class OutlineRendererFeature : ScriptableRendererFeature
{
    public Material outlineMaterial; // 描边材质

    class OutlineRenderPass : ScriptableRenderPass
    {
        private Material outlineMaterial;

        public OutlineRenderPass(Material outlineMaterial)
        {
            this.outlineMaterial = outlineMaterial;
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            var cmd = CommandBufferPool.Get("OutlinePass");

            // 在这里编写描边效果的渲染指令
            // 可以使用CommandBuffer调用Graphics.DrawMesh等方法进行渲染

            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            CommandBufferPool.Release(cmd);
        }
    }

    OutlineRenderPass outlinePass;

    public override void Create()
    {
        outlinePass = new OutlineRenderPass(outlineMaterial); // 创建描边渲染Pass
        outlinePass.renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing; // 设置渲染事件
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        renderer.EnqueuePass(outlinePass);
    }

    // 在这里添加需要的OnEnable和OnDisable方法
    // 参考文档以确保在启用和禁用时正确执行
}