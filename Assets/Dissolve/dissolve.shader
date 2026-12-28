Shader "Unlit/dissolve"
{
    Properties
    {
        _MainTex ("Main Texture", 2D) = "black" {}
        _BumpMap("Normal Map",2D) = "bump"{}
        _Specular("Specular Map", Color) = (1,1,1,1)
        _BumpScale("Bump Scale", Float) = 1
        _Gloss("Gloss", Range(8.0, 256)) = 20
        _lightScale("light Scale", Range(0, 1)) = 1
        
        _NoiseMap("Noise Map", 2D) = "white" {}
        _NoiseMap2("Noise2 Map", 2D) = "white" {}
        _NoiseLerpPower("_Noise Lerp Power", Range(0,1)) = 0.5
        _FlowVector("Flow Vector", Vector) = (0,0,0,0)
        _DissolveThreshold("Dissolve Threshold", Range(0.0, 1.0)) = 0.0
        _LineWidth("Dissolve Line Width", Range(0.0, 0.5)) = 0.2
        [HDR]_DissolveColor1("Dissolve Color1", Color) = (1, 1, 0, 1)
        _DissolveColor1SoftPower("Dissolve Color1 Soft Power", Range(0,0.99)) = 0.9
        [HDR]_DissolveColor2("Dissolve Color2", Color) = (1, 0, 0, 1)
        _DissolveEdgeColor("_Dissolve Edge Color", Color) = (0, 0, 0, 1)
        _DissolveEdgeWidth("Dissolve Edge Width", Range(0.0, 0.5)) = 0.1
        _GradientRange("Gradient Range", Range(0, 1)) = 0
        _Top("_ScanTop", Float) = 1
        _Down("_ScanDown", Float) = 0
        _IsScan("Is Scan(0/1)", Int) = 0
        
    }
    SubShader
    {
        
        //UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Tags { 
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Geometry"
            "RenderType"="Opaque"
            "LightMode"="UniversalForward"
                }
            
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct a2v
            {
                float4 positionOS : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 positionCS : SV_POSITION;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                float2 uv3 : TEXCOORD6;
                float4 tbnp0 : TEXCOORD3;
                float4 tbnp1 : TEXCOORD4;
                float4 tbnp2 : TEXCOORD5;
            };

            CBUFFER_START(UnityPerMaterial)
            half4 _Specular;
            float _BumpScale;
            float _Gloss;
            float _DissolveThreshold;
            float _LineWidth;
            half4 _DissolveColor1;
            half _DissolveColor1SoftPower;
            half4 _DissolveColor2;
            half4 _DissolveEdgeColor;
            float _DissolveEdgeWidth;
            half4 _FlowVector;
            half _lightScale;
            half _GradientRange;
            half _NoiseLerpPower;
            float _Top;
            float _Down;
            int _IsScan;
            
            float4 _MainTex_ST;
            float4 _BumpMap_ST;
            float4 _NoiseMap_ST;
            
            float4 _NoiseMap2_ST;
            CBUFFER_END
            
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);
            TEXTURE2D(_NoiseMap2);
            SAMPLER(sampler_NoiseMap2);

            v2f vert (a2v v)
            {
                v2f o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv0 = TRANSFORM_TEX(v.uv, _MainTex) * _MainTex_ST.xy + _MainTex_ST.zw;
                o.uv1 = TRANSFORM_TEX(v.uv, _BumpMap) * _BumpMap_ST.xy + _BumpMap_ST.zw;
                o.uv2 = TRANSFORM_TEX(v.uv, _NoiseMap) * _NoiseMap_ST.xy + _NoiseMap_ST.zw;
                o.uv3 = TRANSFORM_TEX(v.uv, _NoiseMap2).xyxy * _NoiseMap2_ST.xy * half4(1,1,1.3,1.3) + _NoiseMap2_ST.zw + _FlowVector * _Time.x;

                half3 worldNormal = normalize(TransformObjectToWorldNormal(v.normal));
                half3 worldTangent = normalize(TransformObjectToWorldDir(v.tangent.xyz));
                half3 worldBitangent = normalize(cross(worldNormal, worldTangent) * v.tangent.w);
                float3 worldPos = mul(unity_ObjectToWorld, v.positionOS).xyz;
                o.tbnp0 = float4(worldTangent.x, worldBitangent.x, worldNormal.x, worldPos.x);
                o.tbnp1 = float4(worldTangent.y, worldBitangent.y, worldNormal.y, worldPos.y);
                o.tbnp2 = float4(worldTangent.z, worldBitangent.z, worldNormal.z, worldPos.z);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 positionWS = float3(i.tbnp0.w, i.tbnp1.w, i.tbnp2.w);
                half4 MainTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv0);
                Light light = GetMainLight();
                float3 worldViewDir = normalize(_WorldSpaceCameraPos - positionWS);
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv1));
                bump.xy *= _BumpScale;
                bump.z = sqrt(1.0 - saturate(dot(bump.xy, bump.xy)));
                bump = normalize(half3(dot(i.tbnp0.xyz, bump), dot(i.tbnp1.xyz, bump), dot(i.tbnp2.xyz, bump)));
                half halfLambert = max(0,dot(bump, light.direction)) * 0.5 + 0.5;
                half3 diffuse = MainTex * light.color.rgb * halfLambert;
                float3 hDir = normalize(light.direction + worldViewDir);
                float3 specular = light.color.rgb * _Specular * pow(max(0, dot(bump, hDir)), _Gloss);
                float4 col = float4((diffuse + specular) * _lightScale, 1.0);

                float3 noise1 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.uv2);
                float3 noise2 = SAMPLE_TEXTURE2D(_NoiseMap2,sampler_NoiseMap2, i.uv3);
                float3 noise = lerp(noise1, noise2, _NoiseLerpPower);

                float scan = -_DissolveThreshold * (_Top - _Down) + _Top - positionWS.y;

                float alpha = saturate(scan + noise.r - _DissolveThreshold - _IsScan * (scan + noise.r - _DissolveThreshold - 1)) * (noise.r - _DissolveThreshold);

                //clip(scan);
                
                //_DissolveThreshold = sin(_Time.y/2);
                if (alpha == 0)
                {
                    alpha--; 
                }
                clip(alpha);
                half t = 1 - smoothstep(0.0, _LineWidth, alpha);
                t *= step(_DissolveColor1SoftPower, t);
                half4 _DissolveColor = float4(lerp(_DissolveColor1.rgb,_DissolveColor2.rgb,max(t - _GradientRange, 0)), 1);
                
                col += (_DissolveColor - col) * t * log2(_DissolveThreshold + 1) * 2;
                //强化光效
                half t2 = 1 - smoothstep(0.0, _LineWidth/2, alpha);
                half4 _DissolveColorRim = float4(lerp(_DissolveColor1.rgb,_DissolveColor2.rgb,t2), 1);
                col += (_DissolveColorRim) * t2 * log2(_DissolveThreshold + 1) * 2;

                //灰烬或者其他
                half t3 = 1 - smoothstep(0.0, _DissolveEdgeWidth, alpha);
                half4 _DissolveColorEdge = float4(_DissolveEdgeColor.rgb,1.0);    
                col *= smoothstep(1.001,_DissolveColorEdge, t3-0.05);
                return max(0,col);
            }
            ENDHLSL
        }
        //UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Name "ShadowCaster"
            Tags
            {
                "LightMode" = "ShadowCaster"
            }

            // -------------------------------------
            // Render State Commands
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            //#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            // -------------------------------------
            // Universal Pipeline keywords

            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE

            // This is used during shadow map generation to differentiate between directional and punctual light shadows, as they use different formulas to apply Normal Bias
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            // -------------------------------------
            // Includes
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
}
