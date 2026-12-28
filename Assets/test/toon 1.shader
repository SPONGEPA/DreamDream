Shader "MyShader/toon_test"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTex("Albedo (RGB)", 2D) = "white" {}
        [Normal]_Normal("Normal", 2D) = "bump" {}
        _LightCutoff("Light cutoff", Range(0,1)) = 0.5
        _ShadowBands("Shadow bands", Range(1,4)) = 1
        _LightMap("LightMap", 2D) = "white" {}
        _AoIntensity("AoIntensity", Range(0,1)) = 0.5
        
        _Opacity ("Opacity" , 2D) = "white" {}
        
        [Header(Specular)]
        _SpecularMap("Specular map", 2D) = "white" {}
        _Glossiness("Smoothness", Range(0,1)) = 0.5
        [HDR]_SpecularColor("Specular color", Color) = (0,0,0,1)

        
        [Header(Rim)]
        _RimSize("Rim size", Range(0,1)) = 0
        _RimColor("Rim color", Color) = (0,0,0,1)
        [Toggle(SHADOWED_RIM)]
        _ShadowedRim("Rim affected by shadow", float) = 0

        [Header(Emission)]
        [HDR]_Emission("Emission", Color) = (0,0,0,1)
    }
    SubShader
    {
        
        ZWrite On
        
        pass{
            Tags { 
            "RenderType"="Opaque"
            "LightMode" = "UniversalForward"  
            "RenderPipeline"="UniversalRenderPipeline"
            }
            HLSLPROGRAM
            //#pragma surface surf Standard fullforwardshadows
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS    //接受阴影 
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN      // URP 主光阴影、联机阴影、屏幕空间阴影
            #pragma multi_compile_fragment _ _SHADOWS_SOFT      // URP 软阴影
            
            half4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _Opacity;
            float4 _Opacity_ST;
            sampler2D _Normal;
            float _LightCutoff;
            float _ShadowBands;
            
            sampler2D _LightMap;
            float4 _LightMap_ST;
            
            sampler2D _SpecularMap;
            float4 _SpecularMap_ST;
            half _Glossiness;
            half _AoIntensity;
            half4 _SpecularColor;
      
            float _RimSize;
            half4 _RimColor;

            half4 _Emission;

            struct a2v {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float4 texcoord : TEXCOORD0;
            };

            struct v2f {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 TtoW0 : TEXCOORD1;
                float4 TtoW1 : TEXCOORD2;
                float4 TtoW2 : TEXCOORD3;
                float4 SHADOW_COORDS : TEXCOORD4;
            };

            v2f vert(a2v v)
            {
                v2f o;
                o.pos = TransformObjectToHClip(v.vertex);

                o.uv.xy = v.texcoord.xy * _MainTex_ST.xy + _MainTex_ST.zw;
                o.uv.zw = v.texcoord.xy * _SpecularMap_ST.xy + _SpecularMap_ST.zw;

                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 worldNormal = TransformObjectToWorldNormal(v.normal);
                float3 worldTangent = TransformObjectToWorldDir(v.tangent.xyz);
                float3 worldBinormal = cross(worldNormal, worldTangent) * v.tangent.w;

                o.TtoW0 = float4(worldTangent.x, worldBinormal.x, worldNormal.x, worldPos.x);
                o.TtoW1 = float4(worldTangent.y, worldBinormal.y, worldNormal.y, worldPos.y);
                o.TtoW2 = float4(worldTangent.z, worldBinormal.z, worldNormal.z, worldPos.z);

                //TRANSFER_SHADOW(o);
                o.SHADOW_COORDS = TransformWorldToShadowCoord(worldPos);

                return o;
            }

            half4 frag(v2f i) : SV_Target{
                float3 worldPos = float3(i.TtoW0.w, i.TtoW1.w, i.TtoW2.w);
                Light MainLight = GetMainLight();
                half3 lightDir = normalize(MainLight.direction);
                half3 viewDir = normalize(_WorldSpaceCameraPos.xyz - worldPos.xyz);
                half3 normal = UnpackNormal(tex2D(_Normal, i.uv.xy));
                normal = normalize(half3(dot(i.TtoW0.xyz, normal), dot(i.TtoW1.xyz, normal), dot(i.TtoW2.xyz, normal)));
                half nDotL = saturate(dot(normal, lightDir));
                half Ramp_FaceRatio = saturate(dot( viewDir,normal));
                half diff = round(saturate(nDotL / _LightCutoff) * _ShadowBands) / _ShadowBands;

                Light mainLight = GetMainLight(i.SHADOW_COORDS);
                half shadow = diff * mainLight.shadowAttenuation;

                //UNITY_LIGHT_ATTENUATION(atten, i, worldPos);
                //half stepAtten = round(atten);
                //half shadow = diff * stepAtten;

                
                float3 refl = reflect(lightDir, normal);
                float vDotRefl = dot(viewDir, -refl);
                float smoothness = tex2D(_SpecularMap, i.uv.zw).x * _Glossiness;
                float3 specular = _SpecularColor.rgb * step(1 - smoothness, vDotRefl);
                
                half4 lightMap = tex2D(_LightMap, i.uv.zw);
                float3 h = normalize(viewDir + lightDir);
                float ReflIntensity = lightMap.r * max(dot(h, normal), 0);
                ReflIntensity = step(1 - smoothness, ReflIntensity);

                float Ao = 1 - lightMap.g * _AoIntensity;

                float3 rim = _RimColor * step(1 - _RimSize, 1 - saturate(dot(viewDir, normal)));
                half4 albedo = tex2D(_MainTex, i.uv.xy) * _Color;
                half3 col = (albedo.rgb + specular) * _MainLightColor;
                half4 c;

                #ifdef SHADOWED_RIM
                c.rgb = (col + rim) * (shadow + 1)/2;
                #else
                c.rgb = col * (shadow + 1)/2 + rim;
                #endif

                c.a = albedo.a;
                c.rgb = (c.rgb + albedo.rgb * _Emission.rgb + albedo.rgb * ReflIntensity * Ramp_FaceRatio * MainLight.color) * Ao;
                
                half4 op = tex2D(_Opacity, i.uv.xy);
                clip(op-0.5);
                
                return c;

            }
            ENDHLSL
        }
        
    }
    //FallBack "Diffuse"
}
