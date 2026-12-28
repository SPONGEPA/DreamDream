Shader "URP/URP_Depth"
{
    Properties
    {
        _DepthOffset("_DepthOffset",float) = 1
        _DepthDdgeSize("_DepthDdgeSize",Range(0,1)) = 0.005
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Transparent"
            "Queue"="Transparent"
        }

        HLSLINCLUDE


        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"


        CBUFFER_START(UnityPerMaterial)
        float _DepthOffset,_DepthDdgeSize;
        CBUFFER_END


        TEXTURE2D(_CameraDepthTexture);
        SAMPLER(sampler_CameraDepthTexture);


        // 顶点着色器的输入
        struct a2v
        {
            float3 positionOS : POSITION;
            float4 normalOS : NORMAL;
            float2 texcoord :TEXCOORD0;
        };

        // 顶点着色器的输出
        struct v2f
        {
            float4 positionCS : SV_POSITION;
            float3 normalWS : NORMAL;
            float3 positionWS:TEXCOORD1;
            float4 scrPos : TEXCOORD0;
        };
        ENDHLSL

        Pass
        {
            Name "Pass"
            Tags
            {
                "LightMode" = "UniversalForward"
                "RenderType"="Transparent"
            }

            Blend SrcAlpha OneMinusSrcAlpha


            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag


            // 顶点着色器
            v2f vert(a2v v)
            {
                v2f o;

                VertexPositionInputs  PositionInputs = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = PositionInputs.positionCS;                                        //获取裁剪空间位置
                o.positionWS = PositionInputs.positionWS;                                        //获取世界空间位置信息

                VertexNormalInputs NormalInputs = GetVertexNormalInputs(v.normalOS.xyz);
                o.normalWS.xyz = NormalInputs.normalWS;                                //  获取世界空间下法线信息

                o.scrPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            // 片段着色器
            half4 frag (v2f i) : SV_Target
            {


                float2 screenPos = i.scrPos.xy / i.scrPos.w;
                float depth = SAMPLE_TEXTURE2D(_CameraDepthTexture,sampler_CameraDepthTexture,screenPos);
                float LinearDepth = Linear01Depth(depth,_ZBufferParams);

                float4 col = float4(LinearDepth,LinearDepth,LinearDepth,1);
                return col;
            }
            ENDHLSL
        }
    }
}