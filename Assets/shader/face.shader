Shader "Unlit/face"
{
    Properties
    {
        _MainTex ("MainTex", 2D) = "white" {}
        _ShadowMap ("ShadowMap", 2D) = "white" {}
        _ShadowColor ("ShadowColor", Color) = (1,1,1,1)
        _LerpMax ("LerpMax", Range(0,1)) = 0.5
    }
    SubShader
    {
        
        LOD 100

        Pass
        {
            Tags {
            "RenderType"="Opaque"
            "LightMode" = "UniversalForward"  
            "RenderPipeline"="UniversalRenderPipeline"
            }
            
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _ShadowMap;
            float4 _ShadowMap_ST;
            half4 _ShadowColor;
            float _LerpMax;


            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = TransformObjectToHClip(v.vertex);
                o.uv.xy = v.uv.xy * _MainTex_ST.xy + _MainTex_ST.zw;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float isSahdow = 0;
                
                half4 ShadowMap = tex2D(_ShadowMap, i.uv);
                
                half4 r_ShadowMap = tex2D(_ShadowMap, float2(1 - i.uv.x, i.uv.y));
                float2 Left = normalize(TransformObjectToWorldDir(float3(0, 0, 1)).xz);
                float2 Front = normalize(TransformObjectToWorldDir(float3(1, 1, 0)).xz);	
                float2 LightDir = normalize(GetMainLight().direction.xz);
                float ctrl = 1 - clamp(0, 1, dot(Front, LightDir) * 0.5 + 0.5);
                float ilm = dot(LightDir, Left) > 0 ? ShadowMap.r : r_ShadowMap.r;
                
                isSahdow = step(ilm, ctrl);
                float bias = smoothstep(0, _LerpMax, abs(ctrl - ilm));
                half4 col = tex2D(_MainTex, i.uv);
                if (ctrl > 0.99 || isSahdow == 1)
                    col.xyz = lerp(col , col * _ShadowColor.xyz ,bias);

                
                return col;
            }
            ENDHLSL
        }
    }
}
