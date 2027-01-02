// BlockForge — mer de nuages vue d'en haut : une nappe courbée comme la planète, éclairée par le soleil.
Shader "BlockForge/CloudDeck"
{
    Properties { _Dummy ("-", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BF_Clouds.hlsl"
            float4 _BF_Hor; float _BF_LandSink;

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float2 off = ws.xz - _BF_Planet.xz;
                float R = _BF_CloudH.x - _BF_Planet.y;
                ws.y = _BF_Planet.y + sqrt(max(R * R - dot(off, off), 1.0));
                o.ws = ws;
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }

            float4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 cl = BFCloud(i.ws.xz * _BF_Cloud.y + _BF_Cloud.zw);
                float3 c = lerp(_BF_CloudShade.rgb * 1.12, _BF_CloudLit.rgb, saturate(cl.y * 1.15 + 0.12));
                float dist = distance(i.ws, _WorldSpaceCameraPos);
                float haze = saturate(dist / 2600.0) * 0.75 * (1.0 - _BF_SpaceG);
                c = lerp(c, _BF_Hor.rgb, haze);
                float rim = length(i.ws.xz - _BF_Planet.xz);
                float a = cl.x * (1.0 - smoothstep(_BF_CloudH.y * 0.66, _BF_CloudH.y, rim));
                a *= 1.0 - smoothstep(0.55, 1.0, _BF_LandSink) * 0.9;      // vu de l'espace : les nuages de la planète prennent le relais
                a *= saturate((dist - 4.0) / 30.0);          // s'efface quand on la traverse
                return float4(c, a * 0.96);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
