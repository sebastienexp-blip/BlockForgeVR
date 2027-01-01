// BlockForge — verre : presque invisible de face, reflets du ciel et éclat du soleil aux angles rasants.
Shader "BlockForge/Glass"
{
    Properties { _BaseColor ("Teinte", Color) = (0.55,0.75,0.9,1) _Tint ("Voile", Range(0,0.3)) = 0.035 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor; float _Tint;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 Vd = normalize(_WorldSpaceCameraPos - i.ws); half3 n = normalize(i.n); n *= sign(dot(n, Vd) + 1e-4);
                half nv = saturate(dot(n, Vd)); half f = 1.0h - nv; f = f * f; f = f * f * (1.0h - nv);                       // Fresnel
                half3 R = reflect(-Vd, n);
                half3 sky = SampleSH(R);
                half s = saturate(dot(R, _MainLightPosition.xyz)); s = s * s; s = s * s; s = s * s; s = s * s; half sp = s * s * s * s;
                half a = saturate(_Tint + f * 0.55h);
                half3 col = sky * (0.05h + f * 0.75h) * _BaseColor.rgb + _MainLightColor.rgb * sp * 0.6h;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
