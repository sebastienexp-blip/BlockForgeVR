// BlockForge — étoiles : points nets aux magnitudes variées, scintillement près de l'horizon, cachées par les nuages.
Shader "BlockForge/Star"
{
    Properties { _BaseColor ("Couleur", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-490" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #define BFC_S(uv) SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, uv, 0)
            #include "BF_Clouds.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 dir : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 d = normalize(TransformObjectToWorldDir(v.dir));
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                #if UNITY_REVERSED_Z
                    o.positionCS.z = o.positionCS.w * 0.0000004;
                #else
                    o.positionCS.z = o.positionCS.w * 0.9999996;
                #endif
                float y = d.y, up = saturate(y), air = 1.0 - _BF_SpaceG;
                float rel = _BF_CloudH.x - _WorldSpaceCameraPos.y;
                float fade = smoothstep(0.015, 0.16, y) * saturate(rel * 0.08) * air;
                float2 uv = (_WorldSpaceCameraPos.xz + d.xz * (max(rel, 6.0) / (up + 0.14))) * _BF_Cloud.y + _BF_Cloud.zw;
                float vis = 1.0 - BFCloud(uv).x * fade * 0.97;
                vis *= lerp(smoothstep(0.0, 0.22, y), 1.0, _BF_SpaceG);                          // la brume éteint les étoiles basses
                float tw = 1.0 - air * 0.45 * (1.0 - up) * (0.5 + 0.5 * sin(_Time.y * (5.0 + v.color.a * 9.0) + v.color.a * 91.0));
                o.color = v.color.rgb * _BaseColor.rgb * (vis * tw);
                o.uv = v.uv * 2.0 - 1.0;
                return o;
            }
            float4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float r = length(i.uv);
                float k = exp(-r * r * 9.0) * 1.5 + exp(-r * 4.2) * 0.16 * saturate(1.0 - r);
                return float4(i.color * k, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
