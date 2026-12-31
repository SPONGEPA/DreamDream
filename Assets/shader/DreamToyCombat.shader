Shader "MyShader/DreamToyCombat"
{
    Properties
    {
        [MainColor] _BaseColor ("Shell", Color) = (1, 0.16, 0.39, 1)
        _EdgeColor ("Ink", Color) = (0.22, 0.08, 0.23, 1)
        [Enum(Round,0,Dash,1,Star,2)] _Symbol ("Core", Float) = 0
        [Enum(Jelly,0,HardCandy,1,StarCandy,2)] _Finish ("Candy Finish", Float) = 0
        _BulletSize ("Bullet Size Multiplier", Range(0.8,1.15)) = 1
        _GlossStrength ("Gloss Strength", Range(0,1)) = 0.9
        _GlossSoftness ("Gloss Softness", Range(0.02,0.3)) = 0.16
        _Transparency ("Shell Transparency", Range(0,0.65)) = 0.28
        _RimStrength ("Rim Strength", Range(0,1)) = 0.55
        _StripeColor ("Stripe / Transmission", Color) = (1,0.76,0.83,1)
        _StripeSpeed ("Stripe Speed (rad/s)", Range(-3,3)) = 0.85
        _JellyStrength ("Jelly Flex", Range(0,0.06)) = 0.026
        [Toggle(_TOY_BURST)] _Burst ("Feedback", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Age ("Age", Range(0, 1)) = 0
        [HideInInspector] _Down ("Down", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+30" "DisableBatching"="True" }
        Pass
        {
            Name "DreamToyCombat"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _TOY_BURST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                half4 _StripeColor;
                half _Symbol;
                half _Finish;
                float _BulletSize;
                half _GlossStrength;
                half _GlossSoftness;
                half _Transparency;
                half _RimStrength;
                float _StripeSpeed;
                float _JellyStrength;
                half _Burst;
                float _Age;
                float _Down;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                #if !defined(_TOY_BURST)
                    float3 normalOS : NORMAL;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                #if defined(_TOY_BURST)
                    float2 disc : TEXCOORD0;
                #else
                    float3 positionWS : TEXCOORD0;
                    float3 normalWS : TEXCOORD1;
                    float3 offsetWS : TEXCOORD2;
                    float stripe : TEXCOORD3;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                #if defined(_TOY_BURST)
                    float3 center = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                    float size = length(mul((float3x3)GetObjectToWorldMatrix(), float3(1, 0, 0)));
                    center.xy += input.positionOS.xy * size;
                    output.positionCS = mul(UNITY_MATRIX_P, float4(center, 1));
                    output.disc = input.positionOS.xy * 2;
                #else
                    float3 pos = input.positionOS * _BulletSize;
                    float3 normal = input.normalOS;
                    if (_Finish < 0.5)
                    {
                        float flex = sin(_Time.y * 5.4) * _JellyStrength;
                        float3 stretch = float3(1.0 - 0.5 * flex, 1.0 + flex, 1.0 - 0.5 * flex);
                        pos *= stretch;
                        normal /= stretch;
                    }
                    else if (_Finish < 1.5)
                    {
                        float s, c;
                        sincos(_Time.y * _StripeSpeed + 0.45, s, c);
                        output.stripe = dot(input.positionOS, float3(s, 0.64, c)) * 2.65;
                    }
                    output.positionWS = TransformObjectToWorld(pos);
                    output.positionCS = TransformWorldToHClip(output.positionWS);
                    output.normalWS = TransformObjectToWorldNormal(normal);
                    output.offsetWS = mul((float3x3)GetObjectToWorldMatrix(), pos);
                #endif
                return output;
            }

            #if !defined(_TOY_BURST)
            half4 CandySurface(Varyings input, half3 view, half3 lightDir, half3 lightColor, half3 cameraRight)
            {
                half3 n = normalize(input.normalWS);
                half nv = saturate(dot(n, view));
                half nl = dot(n, lightDir);
                half wrap = saturate(0.62h * nl + 0.38h);
                half3 halfDir = SafeNormalize(lightDir + view);
                half nh = saturate(dot(n, halfDir));
                half fresnel = (1.0h - nv) * (1.0h - nv);
                half gloss = pow(nh, 10.0h / max(_GlossSoftness, 0.02h));
                half3 right = SafeNormalize(cross(view, cross(cameraRight, view)));
                half3 up = cross(view, right);
                float2 mark = float2(dot(input.offsetWS, right), dot(input.offsetWS, up)) * 20.0;
                float px = clamp(max(length(ddx(mark)), length(ddy(mark))), 0.001, 1.0);
                half detail = 1.0 - smoothstep(0.18, 0.55, px);
                float hit = length(mark);
                half shell = smoothstep(1.0 - px * 0.5, 1.0 + px * 0.5, hit);
                half3 pigment = _BaseColor.rgb;
                half3 accent = _StripeColor.rgb;
                if (_Finish < 0.5)
                {
                    half through = saturate(-nl + 0.18h) * (1.0h - nv * nv);
                    pigment = lerp(pigment, accent, through * 0.86h);
                }
                else if (_Finish < 1.5)
                {
                    float width = min(0.23, fwidth(input.stripe) * 0.5);
                    float band = abs(frac(input.stripe + 0.5) - 0.5);
                    half stripe = 1.0 - smoothstep(0.13 - width, 0.16 + width, band);
                    pigment = lerp(pigment, accent, stripe * detail * 0.88h);
                }
                else
                {
                    pigment = lerp(pigment, accent, nv * nv * 0.76h);
                }
                half3 light = min(lightColor, half3(1.35h, 1.35h, 1.35h));
                half3 color = pigment * (0.36h + 0.16h * n.y + wrap * (0.18h + 0.62h * light));
                color += accent * fresnel * _RimStrength;
                color += (0.35h + light) * (gloss + 0.12h * pow(nh, 12.0h)) * _GlossStrength * detail;
                color = lerp(color, _EdgeColor.rgb, 0.84h * smoothstep(0.64h, 1.0h, fresnel));
                float2 a = abs(mark);
                float glyph = hit;
                if (_Symbol > 1.5) glyph = (max(a.x, a.y) + 2.6 * min(a.x, a.y)) * 0.54;
                else if (_Symbol > 0.5) glyph = max(a.x * 0.68, a.y * 1.85);
                half symbol = 1.0 - smoothstep(0.37 - px * 0.25, 0.44 + px * 0.55, glyph);
                color = lerp(color, half3(1, 0.99h, 0.87h), symbol * 0.93h);
                half alpha = 1.0h - _Transparency * shell * nv * detail * (1.0h - gloss);
                return half4(color, alpha);
            }
            #endif

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(_TOY_BURST)
                    float2 p = input.disc;
                    float count = lerp(5.0, 8.0, _Down);
                    float sector = 6.2831853 / count;
                    float angle = atan2(p.y, p.x + 0.00001) + 0.36 + _Age * 0.32;
                    float index = floor(angle / sector + 0.5);
                    float a = angle - index * sector;
                    float r = length(p);
                    float t = 1.0 - (1.0 - _Age) * (1.0 - _Age);
                    float2 q = float2(cos(a), sin(a)) * r;
                    q.x -= lerp(0.38, 0.80, t) + 0.046 * sin(2.0 * index * sector);
                    float size = (1.0 - 0.65 * _Age) * lerp(0.14, 0.12, _Down);
                    float d = (abs(q.x) + abs(q.y) * lerp(2.5, 1.45, _Down)) / size;
                    float aa = min(0.5, max(fwidth(d), 0.01));
                    half alpha = (1.0 - smoothstep(1.0 - aa, 1.0 + aa, d)) * (1.0 - smoothstep(0.44, 1.0, _Age));
                    half3 tint = lerp(_BaseColor.rgb, _EdgeColor.rgb, _Down * step(0.5, frac(index * 0.5)));
                    return half4(lerp(tint, half3(1, 0.96h, 0.84h), saturate(1.0 - d)), alpha * 0.88h);
                #else
                    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                    Light sun = GetMainLight();
                    half3 dir = dot(sun.direction, sun.direction) > 0.01h ? sun.direction : half3(-0.4h, 0.8h, -0.447h);
                    return CandySurface(input, GetWorldSpaceNormalizeViewDir(input.positionWS - input.offsetWS),
                        dir, sun.color, UNITY_MATRIX_V[0].xyz);
                #endif
            }
            ENDHLSL
        }
    }
}
