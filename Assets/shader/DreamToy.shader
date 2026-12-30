Shader "MyShader/DreamToy"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Pigment ("Soft Pigment", Color) = (1, 1, 1, 1)
        _PigmentMix ("Pigment Mix", Range(0, 1)) = 0
        _LightingWeight ("Lighting Weight", Range(0, 1)) = 1
        _ShadeTint ("Shadow Tint", Color) = (0.76, 0.81, 1, 1)
        _Wrap ("Light Wrap", Range(0, 0.75)) = 0.32
        _Smoothness ("Smoothness", Range(0, 1)) = 0.33
        _GlossStrength ("Soft Highlight", Range(0, 0.5)) = 0.14
        _RimColor ("Rim Color", Color) = (0.84, 0.95, 1, 1)
        _RimStrength ("Rim Strength", Range(0, 0.5)) = 0.12
        _CharacterRim ("Character Rim", Range(0, 1)) = 0
        [Toggle(_TOY_CLOUDS)] _Clouds ("Ground Cloud Light", Float) = 0
        [NoScaleOffset] _CloudAtlas ("Cloud Mask (A)", 2D) = "black" {}
        _CloudMotion ("Span / Drift / Phase / Strength", Vector) = (32, 0.18, 0, 0.1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Back
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _Pigment;
            half4 _ShadeTint;
            half _PigmentMix;
            half _LightingWeight;
            half4 _RimColor;
            half _Wrap;
            half _Smoothness;
            half _GlossStrength;
            half _RimStrength;
            half _CharacterRim;
            half _Clouds;
            float4 _CloudMotion;
            half _Cutoff;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "DreamToyForward"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToyVertex
            #pragma fragment ToyFragment
            #pragma shader_feature_local_fragment _TOY_CLOUDS
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #if defined(_TOY_CLOUDS)
                TEXTURE2D(_CloudAtlas);
                SAMPLER(sampler_CloudAtlas);
            #endif

            struct ToyAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ToyVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 fillAndFog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            ToyVaryings ToyVertex(ToyAttributes input)
            {
                ToyVaryings output = (ToyVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fillAndFog = half4(VertexLighting(pos.positionWS, output.normalWS), ComputeFogFactor(pos.positionCS.z));
                return output;
            }

            half4 ToyFragment(ToyVaryings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 n = NormalizeNormalPerPixel(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                baseColor = lerp(baseColor, _Pigment.rgb, _PigmentMix);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light key = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                half wrap = saturate((dot(n, key.direction) + _Wrap) / (1.0h + _Wrap));
                half lit = wrap * key.shadowAttenuation * key.distanceAttenuation;
                half3 tint = lerp(_ShadeTint.rgb, half3(1, 1, 1), lit);
                half3 ambient = max(SampleSH(n), half3(0.13h, 0.13h, 0.13h));
                half3 fill = input.fillAndFog.rgb;
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    for (uint i = 0u; i < count; ++i)
                    {
                        Light extra = GetAdditionalLight(i, input.positionWS, half4(1, 1, 1, 1));
                        fill += LightingLambert(extra.color, extra.direction, n) * extra.distanceAttenuation * extra.shadowAttenuation;
                    }
                #endif
                half3 color = baseColor * (tint * (ambient + key.color * lit) + fill);
                half3 h = SafeNormalize(key.direction + v);
                half gloss = pow(saturate(dot(n, h)), exp2(3.0h + 4.0h * _Smoothness));
                color += key.color * (gloss * _GlossStrength * lit);
                half edge = 1.0h - saturate(dot(n, v));
                half surfaceRim = edge * edge * edge * (0.35h + 0.65h * lit);
                half characterRim = smoothstep(0.39h, 0.97h, edge) * (0.95h - 0.45h * saturate(lit));
                half3 rimTint = lerp(_RimColor.rgb, _RimColor.rgb * _BaseColor.rgb, _CharacterRim);
                color += rimTint * (_RimStrength * lerp(surfaceRim, characterRim, _CharacterRim));
                color = lerp(baseColor, color, _LightingWeight);
                #if defined(_TOY_CLOUDS)
                    float2 cloudUV = input.positionWS.xz - float2(_Time.y * _CloudMotion.y, 0);
                    cloudUV = cloudUV * float2(1.0, 1.45) / max(_CloudMotion.x, 1.0) + float2(_CloudMotion.z, 0.43);
                    half cover = SAMPLE_TEXTURE2D(_CloudAtlas, sampler_CloudAtlas, cloudUV).a;
                    half weight = min(saturate(_CloudMotion.w), 0.18h) * saturate(n.y);
                    color *= 1.0h + weight * (0.24h - cover * half3(1.08h, 0.95h, 0.62h));
                #endif
                return half4(MixFog(color, input.fillAndFog.a), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
