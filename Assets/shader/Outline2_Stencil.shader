Shader "OutlineShader/OutLine2_Stencil"
{
    Properties
    {
        _Color("outline color",color) = (1,1,1,1)
        _Width("outline width",range(0,10)) = 0.2
    }
    Subshader
    {
        Pass
        {
            Name "ForwardLit"
            Tags {
                "LightMode"="SRPDefaultUnlit"
            }
            
            // 剔除操作 
            // Blend [_SrcBlend][_DstBlend]
            // ZWrite[_ZWrite]
            // Cull[_CullMode0]
 
            Stencil {
                Ref 2           // 给模板刷值
                Comp Always     // 始终渲染
                Pass Replace       // 通过Comp测试，且把当前的Ref值2写入Stencil Buffer中
            }
            
            
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
 
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 
            struct appdata
            {
                float4 vertex: POSITION;
            };
 
            struct v2f
            {
                float4 vertex: SV_POSITION;
            };
 
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                return o;
            }
 
            half4 frag(v2f i) : SV_Target
            {
                return half4 (0.5h, 0.0h, 0.0h, 1.0h);
            }
            ENDHLSL
        }
 
        Pass
        {
            Name "Outline"
            Tags {
                "LightMode"="UniversalForward"
            }
 
            // // 剔除
            // Cull [_CullMode1] // Cull Front
 
            Stencil {
                Ref 2
                Comp NotEqual // 不相等才通过，那么相等的都会被pass，所以着色区域不会做任何渲染，因为前面着色区域Ref都是2
                Pass Keep     // Stencil Buffer默认值是0，所以其他地方就保留啦
            }
 
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
 
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 
            struct a2v
            {
                float4 positionOS: POSITION;
                float3 normal:NORMAL;
            };
 
            struct v2f
            {
                float4 positionCS: SV_POSITION;
            };
 
            half4 _Color;
            half _Width;
 

            v2f vert(a2v v) {
                v2f o;
 
                // 1. 模型空间下膨胀
                v.positionOS.xyz += v.normal * _Width * 0.01;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                
                return o;
            }
 
            half4 frag(v2f i) : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }
}