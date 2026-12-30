Shader "MyShader/PorcelainGlaze"
{
    Properties
    {
        [MainColor] _BaseColor ("Porcelain", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.86
        _ReflectionStrength ("Reflection strength", Range(0,0.4)) = 0.16
        [HideInInspector] _BaseMap ("Base", 2D) = "white" {}
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _IsWall ("Wall", Float) = 0
        [HideInInspector] _GlazeBounds ("Origin XZ, inverse size", Vector) = (0,0,0,0)
        [HideInInspector] _ReflectedTiles ("Floor", 2D) = "gray" {}
        [HideInInspector] _ReflectedActors ("Actors", 2D) = "black" {}
        [HideInInspector] _MirrorSlope ("Projection", Vector) = (0,0,0,0)
        [HideInInspector] _PanelCount ("Panel count", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #define MAX_PANELS 8
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _GlazeBounds;
            float4 _MirrorSlope;
            float4 _PanelPoses[MAX_PANELS];
            float4 _PanelAxes[MAX_PANELS];
            float4 _PanelTints[MAX_PANELS];
            float _PanelCount;
            half _Smoothness;
            half _ReflectionStrength;
            half _IsWall;
        CBUFFER_END
        float2 BoardUV(float2 worldXZ)
        {
            return (worldXZ - _GlazeBounds.xy) * _GlazeBounds.zw;
        }
        ENDHLSL

        Pass
        {
            Name "Glaze"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GlazeVertex
            #pragma fragment GlazeFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_ReflectedActors);
            SAMPLER(sampler_ReflectedActors);
            TEXTURE2D(_ReflectedTiles);
            SAMPLER(sampler_ReflectedTiles);

            struct GlazeInput
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct GlazeOutput
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 lightsFog : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            GlazeOutput GlazeVertex(GlazeInput v)
            {
                GlazeOutput o = (GlazeOutput)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.lightsFog = half4(VertexLighting(o.positionWS, o.normalWS), ComputeFogFactor(o.positionCS.z));
                return o;
            }
            float InsideBoard(float2 uv)
            {
                float2 edge = min(uv, 1.0 - uv) / _GlazeBounds.zw;
                return smoothstep(0.0, 0.14, min(edge.x, edge.y));
            }
            float2 PanelLocal(float2 delta, float2 right)
            {
                return float2(dot(delta, right), dot(delta, float2(-right.y, right.x)));
            }
            half3 PanelDiffuse(float3 p, half3 normal, float4 panel, float4 axis, half4 tint)
            {
                float3 toLight = panel.xyz - p;
                float height = max(0.0, toLight.y);
                float2 extent = axis.zw + max(0.5, lerp(0.3, 1.3, tint.w) * height);
                float2 offset = PanelLocal(toLight.xz, axis.xy) / extent;
                float spread = rcp(1.0 + dot(offset, offset));
                float facing = saturate(dot(normal, toLight) * rsqrt(max(0.01, dot(toLight, toLight))));
                float coverage = saturate(4.0 * axis.z * axis.w / (extent.x * extent.y));
                return tint.rgb * (panel.w * coverage * spread * spread * facing * saturate(height) * 0.65);
            }
            half3 RoomLighting(float3 p, half3 normal, half3 ambient)
            {
                float2 uv = BoardUV(p.xz);
                float2 distanceXZ = min(uv, 1.0 - uv) / _GlazeBounds.zw;
                float2 contact = 1.0 - smoothstep(0.0, 0.45, distanceXZ);
                half shade;
                if (_IsWall > 0.5)
                {
                    float corner = dot(contact, abs(normal.zx));
                    float foot = 1.0 - smoothstep(0.0, 0.45, p.y);
                    shade = lerp(0.92, 1.06, smoothstep(0.0, 5.0, p.y))
                          * (1.0 - 0.14 * foot - 0.10 * corner);
                }
                else
                {
                    shade = 1.0 - 0.10 * (contact.x + contact.y) * (1.0 - smoothstep(0.0, 0.45, p.y));
                }
                half3 soft = 0;
                [loop] for (int n = 0; n < (int)_PanelCount; n++)
                    soft += PanelDiffuse(p, normal, _PanelPoses[n], _PanelAxes[n], _PanelTints[n]);
                return (ambient + soft) * shade;
            }
            half3 PanelReflection(float3 p, float3 ray, float4 panel, float4 axis, half4 tint)
            {
                float distanceToPanel = (panel.y - p.y) / max(ray.y, 0.04);
                float2 delta = p.xz + ray.xz * distanceToPanel - panel.xz;
                float2 local = PanelLocal(delta, axis.xy);
                float2 d = abs(local) - axis.zw;
                float edge = length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
                float blur = max(0.09, distanceToPanel * (1.0 - _Smoothness) * lerp(0.12, 0.72, tint.w));
                float core = 1.0 - smoothstep(-blur, blur, edge);
                float halo = exp2(-max(edge, 0.0) * 1.6 / blur);
                float strength = panel.w * 0.85 * step(0.0, distanceToPanel);
                return tint.rgb * strength * (core * 0.76 + halo * 0.24);
            }
            half3 Reflection(float3 p, half3 normal, half3 view, half3 lit)
            {
                float3 ray = reflect(-view, normal);
                float2 uv = BoardUV(p.xz);
                if (ray.y < -0.04 && p.y > 0.0)
                {
                    float2 hit = BoardUV(p.xz - ray.xz * (p.y / ray.y));
                    float2 count = 0.5 / _GlazeBounds.zw;
                    float2 cell = hit * count;
                    float blur = 0.05 + (1.0 - _Smoothness) * 0.5 + min(0.28, 0.06 * p.y);
                    float2 coord = (floor(cell) + 0.5 + 0.5 * (smoothstep(1.0 - blur, 1.0, frac(cell)) - (1.0 - smoothstep(0.0, blur, frac(cell))))) / count;
                    half3 floorColor = SAMPLE_TEXTURE2D_LOD(_ReflectedTiles, sampler_ReflectedTiles, coord, 0).rgb;
                    half fade = InsideBoard(hit) * exp2(-0.38 * p.y);
                    return lerp(lit, floorColor, _ReflectionStrength * fade);
                }
                if (ray.y <= 0.04 || normal.y <= 0.0) return lit;
                float2 ceiling = p.xz + ray.xz * (5.0 - p.y) / ray.y;
                float2 edge = min(BoardUV(ceiling), 1.0 - BoardUV(ceiling)) / _GlazeBounds.zw;
                float wall = 1.0 - smoothstep(-0.35, 0.15, min(edge.x, edge.y));
                half3 room = lerp(half3(0.19, 0.22, 0.29), half3(0.86, 0.86, 0.91), wall);
                half3 panels = 0;
                [loop] for (int n = 0; n < (int)_PanelCount; n++)
                    panels += PanelReflection(p, ray, _PanelPoses[n], _PanelAxes[n], _PanelTints[n]);
                half3 result = lerp(lit, room, _ReflectionStrength * 0.46);
                result += panels * (1.0 - wall) * _ReflectionStrength * 0.72 * (1.0 - 0.45 * saturate(result));
                half4 actor = SAMPLE_TEXTURE2D_LOD(_ReflectedActors, sampler_ReflectedActors, uv, 0.8 + (1.0 - _Smoothness) * 6.0);
                half weight = InsideBoard(uv) * smoothstep(0.92, 1.0, normal.y) * _ReflectionStrength;
                return result + weight * (actor.rgb - result * actor.a);
            }
            half4 GlazeFragment(GlazeOutput i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                InputData lighting = (InputData)0;
                lighting.positionWS = i.positionWS;
                lighting.normalWS = NormalizeNormalPerPixel(i.normalWS);
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    lighting.shadowCoord = float4(lighting.normalizedScreenSpaceUV, 0, 1);
                #else
                    lighting.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                lighting.bakedGI = SampleSH(lighting.normalWS);
                if (_GlazeBounds.z > 0.0)
                    lighting.bakedGI = RoomLighting(i.positionWS, lighting.normalWS, lighting.bakedGI);
                lighting.vertexLighting = i.lightsFog.xyz;
                lighting.shadowMask = half4(1,1,1,1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = _BaseColor.rgb;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                half3 lit = UniversalFragmentPBR(lighting, surface).rgb;
                if (_GlazeBounds.z > 0.0 && _ReflectionStrength > 0.0)
                    lit = Reflection(i.positionWS, lighting.normalWS, lighting.viewDirectionWS, lit);
                return half4(MixFog(lit, i.lightsFog.w), 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ActorMirror"
            Tags { "LightMode"="PorcelainMirror" }
            Cull Off
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MirrorVertex
            #pragma fragment MirrorFragment
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct MirrorOutput
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half height : TEXCOORD1;
            };
            MirrorOutput MirrorVertex(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                MirrorOutput o;
                float3 p = TransformObjectToWorld(positionOS);
                float2 projected = p.xz - p.y * _MirrorSlope.xy;
                float w = 1.0;
                if (_MirrorSlope.w > 0.5)
                {
                    w = max(0.01, _MirrorSlope.z + p.y);
                    projected = (p.xz * _MirrorSlope.z + p.y * _MirrorSlope.xy) / w;
                }
                float2 clipXY = BoardUV(projected) * 2.0 - 1.0;
                #if UNITY_UV_STARTS_AT_TOP
                    clipXY.y = -clipXY.y;
                #endif
                float depth = saturate((p.y + 0.5) / 10.0);
                #if UNITY_REVERSED_Z
                    depth = 1.0 - depth;
                #endif
                o.positionCS = float4(clipXY, depth, 1.0) * w;
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.height = p.y;
                return o;
            }
            half4 MirrorFragment(MirrorOutput i) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                half fade = exp2(-0.36 * max(i.height, 0.0));
                return half4(color.rgb * fade, fade);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
