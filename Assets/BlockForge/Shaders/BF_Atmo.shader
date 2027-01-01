// BlockForge — halo d'atmosphère autour d'une planète (coque vue de l'intérieur, additive).
Shader "BlockForge/Atmosphere"
{
    Properties
    {
        _Atmo ("Couleur", Color) = (0.4,0.65,1,1)
        _R ("Rayon relatif de la surface", Float) = 0.95
        _IsHome ("Planète du joueur", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BF_Clouds.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Atmo; float _R; float _IsHome;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float4 c : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                float3 ctr = TransformObjectToWorld(float3(0, 0, 0));
                o.c = float4(ctr, length(TransformObjectToWorld(float3(1, 0, 0)) - ctr));
                return o;
            }
            float4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = _WorldSpaceCameraPos, d = normalize(i.ws - cam), oc = i.c.xyz - cam;
                float tca = dot(oc, d);
                float3 q = d * tca - oc;                 // point le plus proche du centre
                float b = length(q), Ra = i.c.w, R = Ra * _R;
                float x = saturate((b - R) / (Ra - R));
                float e = pow(1.0 - x, 3.2) * step(0.0, tca);
                float s = dot(q / max(b, 1.0), _BF_SunDirG.xyz);
                float3 col = lerp(_Atmo.rgb * float3(1.6, 0.6, 0.35), _Atmo.rgb, smoothstep(-0.05, 0.35, s)) * smoothstep(-0.30, 0.25, s);
                col += _BF_SunColG.rgb * (pow(saturate(dot(d, _BF_SunDirG.xyz)), 90.0) * 0.5 * e);
                float vis = _BF_SpaceG;
                return float4(col * (e * _Atmo.a * vis), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
