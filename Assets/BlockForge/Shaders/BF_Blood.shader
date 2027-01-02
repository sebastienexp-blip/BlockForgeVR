// BlockForge — sang : film liquide rouge sombre, reflet net du soleil et léger reflet du ciel en rasant seulement.
// (le matériau standard donnait de grandes plages gris clair en étoile sur les flaques)
Shader "BlockForge/Blood"
{
    Properties
    {
        _BaseColor ("Couleur", Color) = (0.30, 0.008, 0.012, 1)
        _Wet ("Humidité (1 frais, 0 sec)", Range(0, 1)) = 1
        _Flat ("Tache à plat (1) ou volume (0)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+5" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor; half _Wet, _Flat;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BF_Clouds.hlsl"
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half fog : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz); o.positionCS = p.positionCS; o.ws = p.positionWS;
                float3 up = TransformObjectToWorldNormal(float3(0, 1, 0)), n = TransformObjectToWorldNormal(v.normalOS);
                o.n = normalize(lerp(n, up, _Flat * 0.86)); o.fog = ComputeFogFactor(p.positionCS.z); return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.n), vd = normalize(GetWorldSpaceViewDir(i.ws));
                // surface du liquide : ondulation douce, et grain plus fin quand il a séché
                float2 q = i.ws.xz * 2.1 + i.ws.y * float2(1.7, 1.3);
                half a0 = BFC_S(q).g, a1 = BFC_S(q + float2(0.02, 0)).g, a2 = BFC_S(q + float2(0, 0.02)).g;
                half3 t1 = normalize(cross(n, abs(n.y) > 0.9h ? half3(1, 0, 0) : half3(0, 1, 0))), t2 = cross(n, t1);
                n = normalize(n + (t1 * (a0 - a1) + t2 * (a0 - a2)) * lerp(0.9h, 0.5h, _Wet));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half at = l.shadowAttenuation, ndl = saturate(dot(n, l.direction));
                half thick = 0.72h + 0.5h * a0;                                     // le film est plus sombre là où il est épais
                half3 alb = _BaseColor.rgb * thick;
                half3 amb = SampleSH(n);
                half3 col = alb * (amb + l.color * (ndl * at));
                half3 h = normalize(l.direction + vd); half nh = saturate(dot(n, h));
                half gl = lerp(26.0h, 420.0h, _Wet);
                col += l.color * (pow(nh, gl) * lerp(0.05h, 1.3h, _Wet) * at * ndl);
                half f = pow(1.0h - saturate(dot(n, vd)), 5.0h);
                half3 r = reflect(-vd, n); r.y = abs(r.y);
                col += SampleSH(r) * ((0.018h + 0.34h * f) * _Wet);
                return half4(MixFog(col, i.fog), 1.0h);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            V vertDepth (A v) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half fragDepth (V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
    FallBack Off
}
