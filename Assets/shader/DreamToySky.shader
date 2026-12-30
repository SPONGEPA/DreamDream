Shader "MyShader/DreamToySky"
{
    Properties
    {
        [NoScaleOffset] _CloudAtlas ("Clouds and Hills (Linear)", 2D) = "black" {}
        _Zenith ("High Sky", Color) = (0.25, 0.56, 0.9, 1)
        _Haze ("Horizon", Color) = (0.91, 0.91, 1, 1)
        _Hills ("Distant Hills", Color) = (0.46, 0.54, 0.8, 1)
        _Shade ("Cloud Shade", Color) = (0.68, 0.8, 0.99, 1)
        _Sun ("Sunlit Cloud", Color) = (1, 0.98, 0.93, 1)
        _SkyLayout ("Span / Horizon Z / Phase / Drift", Vector) = (36, 9, 0, 0.18)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+400" }
        Pass
        {
            Name "DreamToyCloudsea"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudAtlas);
            SAMPLER(sampler_CloudAtlas);
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Haze;
                half4 _Hills;
                half4 _Shade;
                half4 _Sun;
                float4 _SkyLayout;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 plane : TEXCOORD0;
            };

            Varyings SkyVertex(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.plane = TransformObjectToWorld(positionOS).xz;
                return output;
            }

            half ridge(float2 uv)
            {
                uv.y = clamp(uv.y, 0.04, 0.96);
                return SAMPLE_TEXTURE2D(_CloudAtlas, sampler_CloudAtlas, uv).b;
            }

            half3 cloudLayer(half3 sky, float2 uv, half opacity)
            {
                half2 cloud = SAMPLE_TEXTURE2D(_CloudAtlas, sampler_CloudAtlas, uv).rg;
                return lerp(sky, lerp(_Shade.rgb, _Sun.rgb, cloud.g), cloud.r * opacity);
            }

            half4 SkyFragment(Varyings input) : SV_Target
            {
                float span = max(1.0, _SkyLayout.x);
                float2 uv = (input.plane - float2(0, _SkyLayout.y)) / span;
                float wind = _Time.y * _SkyLayout.w / span;
                uv.x += _SkyLayout.z;
                half3 sky = lerp(_Haze.rgb, _Zenith.rgb, smoothstep(-0.05, 0.48, uv.y));
                sky = cloudLayer(sky, uv * float2(1.42, 2.2) + float2(0.23 - wind * 0.36, 0.16), 0.53h);
                half farHills = ridge(uv * float2(1.12, 1.85) + float2(0.32, 0.36));
                half nearHills = ridge(uv * float2(0.82, 1.55) + float2(-0.12, 0.54));
                sky = lerp(sky, _Hills.rgb, farHills * 0.46h);
                sky = lerp(sky, _Hills.rgb, nearHills * 0.76h);
                sky = lerp(sky, _Shade.rgb, 0.65h * (1.0h - smoothstep(-0.29, 0.03, uv.y)));
                sky = cloudLayer(sky, uv * float2(0.84, 1.29) + float2(-wind, 0.45), 0.94h);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
