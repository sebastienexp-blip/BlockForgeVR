// BlockForge — effets : fumée, feu, lueurs, étoiles, anneaux, aurores, interface. Non éclairé (éclairage ambiant en option),
// couleur par sommet, mélange réglable, brouillard et « très loin » (collé au fond) en option.
Shader "BlockForge/Fx"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Couleur", Color) = (1,1,1,1)
        _Src ("Source", Float) = 5
        _Dst ("Destination", Float) = 10
        _ZW ("Écrit la profondeur", Float) = 0
        _Cull ("Faces", Float) = 0
        _P ("brouillard, lointain, éclairé, intensité", Vector) = (1,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst] ZWrite [_ZW] Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; float4 _BaseColor; float4 _P; float _Src, _Dst, _ZW, _Cull;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float fog : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.fog = ComputeFogFactor(o.positionCS.z);
                if (_P.y > 0.5)
                {
                    #if UNITY_REVERSED_Z
                        o.positionCS.z = o.positionCS.w * 0.0000005;
                    #else
                        o.positionCS.z = o.positionCS.w * 0.9999995;
                    #endif
                }
                float4 c = v.color * _BaseColor;
                if (_P.z > 0.5)
                {
                    float3 l = SampleSH(float3(0, 1, 0)) + _MainLightColor.rgb * 0.55;
                    c.rgb *= min(l, 1.15);
                }
                o.color = c;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            float4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.color;
                float add = step(_Dst, 1.5);                 // additif : le brouillard éteint la lueur
                t.rgb *= _P.w;
                if (_P.x > 0.5)
                {
                    #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                        float f = ComputeFogIntensity(i.fog);
                    #else
                        float f = 1.0;
                    #endif
                    t.rgb = lerp(MixFog(t.rgb, i.fog), t.rgb * f, add);
                }
                return t;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
