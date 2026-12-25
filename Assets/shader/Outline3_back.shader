Shader "OutlineShader/OutLine3_back"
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
            cull Back
            
            Tags {
                "LightMode"="SRPDefaultUnlit"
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
            cull Front
            
            Tags {
                "LightMode"="UniversalForward"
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
                //v.positionOS.xyz += v.normal * _Width * 0.01;
                //o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                float4 pos = mul(UNITY_MATRIX_MV, v.positionOS); 
                float3 normal = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);  
                normal.z = -0.5;
                pos = pos + float4(normalize(normal), 0) * _Width;
                o.positionCS = mul(UNITY_MATRIX_P, pos);
                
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