Shader "Beat Saber Custom Avatars/Stereo Render"
{
	Properties
	{
	}

	SubShader
	{
		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			#include "UnityCG.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float2 uv : TEXCOORD0;

				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct v2f
			{
				float4 vertex : SV_POSITION;
				float4 screenPos : TEXCOORD0;

				UNITY_VERTEX_OUTPUT_STEREO
			};
			
			#ifdef UNITY_SINGLE_PASS_STEREO
				UNITY_DECLARE_TEX2DARRAY(_ReflectionTex);
			#else
				UNITY_DECLARE_TEX2D(_ReflectionTex);
			#endif

			v2f vert(appdata v)
			{
				v2f o;

				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_INITIALIZE_OUTPUT(v2f, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

				o.vertex = UnityObjectToClipPos(v.vertex);
				o.screenPos = ComputeScreenPos(o.vertex);

				return o;
			}

			half4 frag(v2f i) : SV_Target
			{
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

				float2 screenUV = i.screenPos.xy / i.screenPos.w;

				#ifdef UNITY_SINGLE_PASS_STEREO
				float4 scaleOffset = unity_StereoScaleOffset[unity_StereoEyeIndex];
				screenUV = (screenUV - scaleOffset.zw) / scaleOffset.xy;
				return UNITY_SAMPLE_TEX2DARRAY(_ReflectionTex, float3(screenUV, unity_StereoEyeIndex));
				#else
				return UNITY_SAMPLE_TEX2D(_ReflectionTex, screenUV);
				#endif

			}
			ENDCG
		}
	}
}
