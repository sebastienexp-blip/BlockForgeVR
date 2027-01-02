// BlockForge — vision à rayons X : os et organes lumineux, vus à travers le corps.
Shader "BlockForge/XRay"
{
    Properties { _BaseColor ("couleur (a : force)", Color) = (0.5, 0.8, 1, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+60" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off ZTest Always Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; half3 n : TEXCOORD0; float3 v : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(ws); o.n = TransformObjectToWorldNormal(i.normalOS); o.v = GetWorldSpaceViewDir(ws); return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half k = saturate(dot(normalize(i.n), normalize((half3)i.v))); half rim = pow(1.0h - k, 1.6h);
                return half4(_BaseColor.rgb * (_BaseColor.a * (0.16h + 0.95h * rim)), 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
