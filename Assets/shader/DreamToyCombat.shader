Shader "MyShader/DreamToyCombat"
{
    Properties
    {
        [MainColor] _BaseColor ("Shell", Color) = (1, 0.16, 0.39, 1)
        _EdgeColor ("Ink", Color) = (0.22, 0.08, 0.23, 1)
        _Symbol ("Core: round / dash / star", Float) = 0
        [Toggle(_TOY_BURST)] _Burst ("Feedback", Float) = 0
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
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _TOY_BURST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                half _Symbol;
                half _Burst;
                float _Age;
                float _Down;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 disc : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 center = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                float size = length(mul((float3x3)GetObjectToWorldMatrix(), float3(1, 0, 0)));
                center.xy += input.positionOS.xy * size;
                output.positionCS = mul(UNITY_MATRIX_P, float4(center, 1));
                output.disc = input.positionOS.xy * 2;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.disc;
                #if defined(_TOY_BURST)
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
                    p *= 2.0;
                    float r = length(p);
                    float px = clamp(length(float2(ddx(p.x), ddy(p.x))), 0.001, 0.76);
                    float outline = clamp(px * 0.95, 0.12, 0.54);
                    half alpha = 1.0 - smoothstep(1.0 + outline - px * 0.5, 1.0 + outline + px * 0.5, r);
                    float2 mark = abs(p);
                    float core = r;
                    if (_Symbol > 1.5) core = (max(mark.x, mark.y) + 2.6 * min(mark.x, mark.y)) * 0.58;
                    else if (_Symbol > 0.5) core = max(mark.x * 0.74, mark.y * 2.1);
                    half3 shell = _BaseColor.rgb * (0.79h + 0.21h * saturate(0.5 + p.y));
                    shell = lerp(shell, half3(1, 0.99h, 0.87h), 1.0 - smoothstep(0.31, 0.43 + px * 0.25, core));
                    float gloss = length((p - float2(-0.34, 0.51)) * float2(0.8, 1.3));
                    shell = lerp(shell, half3(1, 1, 1), 0.8h * (1.0 - smoothstep(0.08, 0.17 + px * 0.12, gloss)));
                    return half4(lerp(shell, _EdgeColor.rgb, smoothstep(1.0 - px * 0.5, 1.0 + px * 0.5, r)), alpha);
                #endif
            }
            ENDHLSL
        }
    }
}
