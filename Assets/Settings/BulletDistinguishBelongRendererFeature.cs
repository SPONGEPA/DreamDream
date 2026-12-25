using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor.Rendering.Universal;
using UnityEngine.Rendering.Universal;

public class BulletDistinguishBelongRendererFeature : ScriptableRendererFeature
{
    class BulletDistinguishBelongPass : ScriptableRenderPass
    {
        private Material _material;
        private Mesh _mesh;

        public BulletDistinguishBelongPass(Material material, Mesh mesh)
        { 
            _material = material;
            _mesh = mesh;
        }
        
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            CommandBuffer cmd = CommandBufferPool.Get(name: "LensFlarePass");
            // 从 renderingData 参数中获取相机数据。
            Camera camera = renderingData.cameraData.camera;
            // 设置投影矩阵以便 Unity 在屏幕空间中绘制四边形
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
            // 添加scale变量，y坐标使用Camera纵横比
            Vector3 scale = new Vector3(1, camera.aspect, 1);
            // 在 Light 的屏幕空间位置为每个 Light 绘制一个四边形。
            foreach (VisibleLight visibleLight in renderingData.lightData.visibleLights)
            {
                Light light = visibleLight.light;
                // 将每个光源的位置从世界空间到视口空间。
                Vector3 position =
                    camera.WorldToViewportPoint(light.transform.position) * 2 - Vector3.one;
                // 将四边形的 z 坐标设置为 0，以便 Uniy 将它们绘制在同一平面上。
                position.z = 0;
                //更改 cmd.DrawMesh 方法中的 Matrix4x4 参数以使用位置和比例变量。
                cmd.DrawMesh(_mesh, Matrix4x4.TRS(position, Quaternion.identity, scale),
                    _material, 0, 0);
            }
            //cmd.DrawMesh(_mesh, Matrix4x4.identity, _material, 0, 0);
            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
            Debug.Log(message: "The Execute() method runs.");
        }
    }

    private BulletDistinguishBelongPass _lensFlarePass;
    public Material material;
    public Mesh mesh;
    
    public override void Create()
    {
        _lensFlarePass = new BulletDistinguishBelongPass(material, mesh);
        _lensFlarePass.renderPassEvent = RenderPassEvent.AfterRenderingSkybox;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (material != null && mesh != null)
        {
            renderer.EnqueuePass(_lensFlarePass);
        }
    }
}
