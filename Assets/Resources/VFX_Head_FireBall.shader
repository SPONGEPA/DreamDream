Shader "Unlit/VFX_Head"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [HDR]_Color1 ("Color1", Color) = (1,0,0,1)
        [HDR]_Color2 ("Color2", Color) = (0,0,1,1)
        //_VerticalBillboarding ("Vertical Restraints", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent"
             "Queue"="Transparent"
            "RenderPipline" = "UniversalPipline"
        }
        LOD 100
        Cull Off
        ZWrite Off
        Blend One One

        Pass
        {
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

            CBUFFER_START(UnityPerMaterial)
            half4 _Color1;
            half4 _Color2;
            //float _VerticalBillboarding;
            float4 _MainTex_ST;
            SAMPLER(sampler_MainTex);
            CBUFFER_END
            //sampler2D _MainTex;
            TEXTURE2D(_MainTex);

            v2f vert (appdata v)
            {
                //float3 center = float3(0,0,0);
                //float3 viewer = TransformWorldToObject(_WorldSpaceCameraPos);
                //float3 normalDir = viewer - center;
                //normalDir.y = normalDir.y * _VerticalBillboarding;
                //normalDir = normalize(normalDir);
                //float3 upDir = abs(normalDir.y) > 0.999? float3(0,0,1):float3(0,1,0);
                //float3 rightDir = normalize(cross(normalDir, upDir));
                //upDir = normalize(cross(rightDir,normalDir));
                //float3 centerOffs = v.vertex.xyz - center;
                //float3 localPos = center + rightDir * centerOffs.x + upDir * centerOffs.y + normalDir * centerOffs.z;  
                v2f o;
                o.vertex = TransformObjectToHClip(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                // sample the texture
                //half4 Tex = tex2D(_MainTex, i.uv);
                half4 Tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half4 col = lerp(_Color1,_Color2,Tex);
                col *= Tex;
                //col.a = clamp(Tex,(0,0,0,0),(1,1,1,1));
                return col;
            }
            ENDHLSL
        }
    }
}
