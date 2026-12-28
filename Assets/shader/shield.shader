Shader "MyShader/shield"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color("颜色",Color)=(1,1,1,1)
        _Strength("波浪度",Range(0,1))=0
        _width("扩散宽度",Range(0,20))=2
        _FresnelPower("菲涅尔power",Range(0,10))=5
        _FresnelScale("菲涅尔比例",Range(0,1))=1
        
        _Height("高度", Float) = 100
        _NoiseMap("噪声贴图", 2D) = "white" {}
        _NoiseFlow("噪声扰动程度", Vector) = (0,0,0,0)
        
        
        _DepthOffset("_DepthOffset",float) = 1
        _DepthDdgeSize("_DepthDdgeSize",Range(0,0.5)) = 0.005
        _Emiss("_Emiss",float) = 1
        _RimPower("_RimPower",float) = 1
        
        

        _MaskRadius("遮罩半径",Range(0,3))=0
        _MaskSmooth("羽化",Range(0,1))=0
        [HDR]_CollisionColor("碰撞颜色",Color)=(1,1,1,1)
        [HDR]_ThroughColor("穿过颜色",Color)=(1,1,1,1)

    }
    SubShader
    {
        Pass
        {
            Tags { "RenderType"="Transparent"
             "Queue"="Transparent"
            "RenderPipline" = "UniversalPipline"
            }
        
            Blend One one ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            //#pragma hull hullProgram
            //#pragma domain ds

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct VertexInput
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangent : TANGENT; 
                float2 uv : TEXCOORD0;
            };

            struct VertexOutput
            {
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                float3 normalWS : NORMAL;
                float4 tangent : TANGENT;
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD2;
                float4 positionNDC : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
            //half4 _Color;
            float _DepthOffset,_DepthDdgeSize,_Emiss,_RimPower;
            half4 _ThroughColor;
            float _Strength;
            float _width;
            float _FresnelPower;
            half4 _Color;
            float _FresnelScale;
            float _MaskSmooth;
            half4 _CollisionColor;
            float _Toggle;

            half _Height;
            half4 _NoiseFlow;
            
            float _MaskRadius;

            float4 _InteractPoint[10];
            float _currentInteractNum = 0;
            float _MaxHit = 10;
            float hitDis[10];
            
            float4 _MainTex_ST;
            float4 _NoiseMap_ST;
            CBUFFER_END

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            
            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);
            
            //TEXTURE2D(_CameraDepthTexture);
            //SAMPLER(sampler_CameraDepthTexture);
            //sampler2D _MainTex;
            
            ////交互参数
            //float _HitArray;
            //float3 _HitPos[10];
            //float _HitRange;
            //float _HitDistence[10];
            //float _HitOffsetIntensity;
            //float3 _HitLimitHeight;
            
            VertexOutput vert (VertexInput i)
            {
                VertexOutput o;
                o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                
                o.uv2 = TRANSFORM_TEX(i.uv, _NoiseMap) * _NoiseMap_ST.xy + _NoiseMap_ST.zw + _Time.x * _NoiseFlow;

                float2 vertexOffsetUV = i.uv * _NoiseMap_ST.xy + _NoiseMap_ST.zw + _Time.x * _NoiseFlow;
                half4 noiseMap = _NoiseMap.SampleLevel( sampler_NoiseMap, vertexOffsetUV ,0 );
                //half4 noiseMap = SAMPLE_TEXTURE2D(_NoiseMap, sampler_MainTex, o.uv2);
                i.positionOS.xyz += i.normalOS * noiseMap.r/10;
                //i.positionOS.x
                
                VertexPositionInputs vertexInput = GetVertexPositionInputs(i.positionOS);
                o.positionCS = TransformObjectToHClip(i.positionOS);
                o.positionWS = TransformObjectToWorld(i.positionOS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionNDC = vertexInput.positionNDC;
                return o;
            }


            half4 frag (VertexOutput i) : SV_Target
            {
                
                //float4 col = tex2D(_MainTex, i.uv);
                half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half4 noiseMap = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.uv2);
                half3 N = normalize(i.normalWS);
                half3 L = normalize(_WorldSpaceCameraPos - i.positionWS);
                half NdotL = dot(N, L);
                half fresnel = 1 - saturate(NdotL);
                half areaAlpha = max(0,(_Height - i.positionWS.y) / _Height);
                
                float2 screenUV = i.positionCS.xy / _ScreenParams.xy;

                //SAMPLER(_CameraDepthTexture);
                //float rawDepth = SampleSceneDepth(screenUV);
                //float depthMap = SAMPLE_TEXTURE2D(_CameraDepthTexture,sampler_CameraDepthTexture,screenUV);
                //float EyeDepth = LinearEyeDepth(depthMap, _ZBufferParams);
                //float Depth = Linear01Depth(rawDepth, _ZBufferParams);
                //float diff = saturate(abs(i.positionNDC.z - Depth) / 2);

                float2 SS_texcoord = i.positionCS.xy / _ScreenParams.xy;                                 //屏幕uv

                //计算深度缓存
                float4 depthcolor = SAMPLE_TEXTURE2D(_CameraDepthTexture,sampler_CameraDepthTexture,SS_texcoord);
                float depthbuffer = Linear01Depth(depthcolor,_ZBufferParams);              //线性深度缓存


                float depth = i.positionCS.z;
                depth = Linear01Depth(depth,_ZBufferParams);                               //获取模型线性深度

                float edge = saturate(depth - depthbuffer + _DepthDdgeSize) * 5  * _DepthOffset;

                //获取摄像机
                float3 WSview = normalize(_WorldSpaceCameraPos - i.positionWS);     //获取世界空间下视角方向V
                float fresnel2 =saturate(pow((1 - dot(i.normalWS,WSview)),_RimPower) * _Emiss);             //1-NdotV

                float alpha = edge + fresnel2;
                
                
                half4 col2 = fresnel * _Color * areaAlpha * noiseMap.r;
                col2.a = fresnel * areaAlpha * noiseMap.r;
                //col2 = lerp(col2, _CollisionColor/5, diff);
                float dis;
                
                for (int num = 0; num<_MaxHit;num++)
                {
                    if (hitDis[num] > 9000)
                    {
                        continue;
                    }
                    dis = length(i.positionWS - _InteractPoint[num].xyz);
                    col2.rgb += max(0 , _CollisionColor * smoothstep(0.1, 1, 10 / hitDis[num]) * 
                        (smoothstep(0.5f, 1.0f, 1.0f / clamp((dis - hitDis[num]) * 100,1.0f,10.0f)) - smoothstep(0.5f, 1.0f, 1.0f / clamp((dis - hitDis[num] + _width + 1)*100, 1.0f, 10.0f)))
                        )*saturate(0.55/dis+0.0001);
                    //col2 += max(0 , _CollisionColor * step(0 , sin(_Time.y)));
                }
                //float dt=smoothstep(_MaskRadius+_MaskSmooth,_MaskRadius-_MaskSmooth,distance(worldPos,_InteractPoint));
                //return _Color * _CollisionColor * _Toggle;
                //clip(col2.a - 0.001);
                return col2 + edge * _ThroughColor;
            }
            ENDHLSL
        }
    }
}
