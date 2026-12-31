Shader "DreamToy/Domino Morning"
{
    Properties
    {
        [MainTexture] _BaseMap("Morning", 2D) = "white" {}
        _ShadowStrength("Dynamic Shadows", Range(0, 1)) = 0.28
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Morning"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _ShadowStrength;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float4 tint : TEXCOORD3;
            };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, float3 normalOS : NORMAL, float4 tint : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.uv = uv;
                o.normal = TransformObjectToWorldNormal(normalOS);
                o.tint = float4(SRGBToLinear(tint.rgb), tint.a * 255.0);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float kind = floor((i.tint.a + 0.5) / 50.0);
                half ao = saturate((i.tint.a - 50.0 * kind) / 46.0);
                half3 n = normalize(i.normal);
                half3 rgb = i.tint.rgb;
                if (kind > 3.5)
                {
                    half h = saturate((i.world.y + 15.0) / 65.0);
                    return half4(lerp(half3(.79,.92,.96), half3(.31,.66,.91), h), 1);
                }
                if (kind > 2.5) return half4(rgb * 1.45, 1);
                half2 textureRG = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rg;
                half grain = kind > 1.5 ? textureRG.g : textureRG.r;
                rgb *= 1 + (grain - .5h) * (kind > .5 ? .17h : .035h);
                float2 floorUV = .5 - i.world.xz / 96;
                half contact = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, floorUV).b;
                ao *= lerp(1, .58 + .42 * contact, saturate(1 - abs(i.world.y) * 4));
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.world);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half visibility = lerp(1.0h, sun.shadowAttenuation, _ShadowStrength);
                half3 ambient = lerp(half3(.52,.41,.35), half3(.70,.78,.89), .5h + .5h * n.y);
                half diffuse = saturate(dot(n, sun.direction) * .72h + .28h);
                float3 toWindow = float3(0, 10, -30) - i.world;
                half window = saturate(dot(n, normalize(toWindow))) * saturate(1 - length(toWindow) / 47);
                half3 light = ambient + .48h * diffuse * sun.color * visibility + half3(.56,.41,.23) * window;
                return half4(rgb * light * ao, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
