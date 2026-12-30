Shader "MyShader/LightPanel"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (1,1,1,1)
        _Intensity ("Intensity", Range(0,5)) = 1
        _Softness ("Softness", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "LightPanel"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex PanelVertex
            #pragma fragment PanelFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Intensity;
                half _Softness;
            CBUFFER_END
            float4 PanelVertex(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }
            half4 PanelFragment() : SV_Target
            {
                return half4(_BaseColor.rgb * _Intensity, 1.0);
            }
            ENDHLSL
        }
    }
}
