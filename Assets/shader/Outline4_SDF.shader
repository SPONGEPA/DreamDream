//-----------------------------【边缘检测】-----------------------------
Shader "OutlineShader/Outline4_SDF" {
	//-----------------------------【属性】-----------------------------
	Properties {
		//_MainTex ("Base (RGB)", 2D) = "white" {}
		// 描边程度
		_EdgeOnly ("Edge Only", Float) = 1.0
		// 边缘颜色
		_EdgeColor ("Edge Color", Color) = (0, 0, 0, 1)
	}
	//-----------------------------【子着色器】-----------------------------
	SubShader {
		Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Transparent"
            "Queue"="Transparent"
        }
		Pass {
			
			ZTest Always Cull Off ZWrite Off
			
			HLSLPROGRAM
			
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

			
			#pragma vertex vert  
			#pragma fragment frag
			
			//sampler2D _MainTex;  
			half _EdgeOnly;
			half4 _EdgeColor;

			
			//TEXTURE2D(_MainTex);
			//SAMPLER(sampler_MainTex);
			//float4 _MainTex_TexelSize;
			TEXTURE2D_X(_CameraDepthTexture);
			SAMPLER(sampler_CameraDepthTexture);
			float4 _CameraDepthTexture_TexelSize;

			struct a2v
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
				half2 texcoord : TEXCOORD0;
            };

			struct v2f {
				float4 positionCS : SV_POSITION;
				half2 uv[9] : TEXCOORD1;
				float4 scrPos : TEXCOORD0;
			};
			  
			//-----------------------------【顶点着色器】-----------------------------
			v2f vert(a2v v) {
				v2f o;
				o.positionCS = TransformObjectToHClip(v.positionOS);
				
				half2 uv = v.texcoord;
				o.scrPos = ComputeScreenPos(o.positionCS);
				//计算周围像素的纹理坐标位置，其中4为原始点，
				o.uv[0] = uv + o.scrPos.xy * half2(-1, -1);
				o.uv[1] = uv + o.scrPos.xy * half2(0, -1);
				o.uv[2] = uv + o.scrPos.xy * half2(1, -1);
				o.uv[3] = uv + o.scrPos.xy * half2(-1, 0);
				o.uv[4] = uv + o.scrPos.xy * half2(0, 0);		//原点
				o.uv[5] = uv + o.scrPos.xy * half2(1, 0);
				o.uv[6] = uv + o.scrPos.xy * half2(-1, 1);
				o.uv[7] = uv + o.scrPos.xy * half2(0, 1);
				o.uv[8] = uv + o.scrPos.xy * half2(1, 1);

				return o;
			}
			
			// 转换为灰度
			half4 luminance(half4 color) {
				return  0.299 * color.r + 0.587 * color.g + 0.114 * color.b; 
			}
			
			//-----------------------------【片元着色器】-----------------------------
			half4 frag(v2f i) : SV_Target {
				//half edge = Sobel(i);
				const half Gx[9] = {-1, -2, -1,
									0,  0,  0,
									1,  2,  1};	
				const half Gy[9] = {-1,  0,  1,
									-2,  0,  2,
									-1,  0,  1};		
				
				half texColor;
				half edgeX = 0;
				half edgeY = 0;
				float2 screenPos = i.scrPos.xy / i.scrPos.w;
                float depth = SAMPLE_TEXTURE2D_X(_CameraDepthTexture,sampler_CameraDepthTexture,i.uv[4]);
                float LinearDepth = Linear01Depth(depth,_ZBufferParams);
				for (int it = 0; it < 9; it++) {
					// 转换为灰度值
					//texColor = luminance(LinearDepth);
					//depth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,sampler_CameraDepthTexture,i.uv[it]);
					//LinearDepth = Linear01Depth(depth,_ZBufferParams);
					edgeX += LinearDepth * Gx[it];
					edgeY += LinearDepth * Gy[it];
				}
				// 合并横向和纵向
				half edge = 1 - (abs(edgeX) + abs(edgeY));
				half4 edgeColor = lerp(_EdgeColor, LinearDepth, edge);
				edgeColor = lerp(edgeColor * depth,edgeColor, _EdgeOnly);
				return LinearDepth;
 			}
			
			ENDHLSL
		} 
	}
	FallBack Off
}