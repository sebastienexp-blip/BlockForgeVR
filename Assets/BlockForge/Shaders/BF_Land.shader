// BlockForge — terres lointaines : prairies, forêts, falaises, neiges et plages choisies au pixel d'après l'altitude, la pente
// et le bruit (aucune facette visible), relief de détail, ombres des nuages qui passent, fondu dans la planète vue de l'espace.
Shader "BlockForge/Land"
{
    Properties
    {
        _ColGrass ("Herbe", Color) = (0.36,0.46,0.22,1)
        _ColGrass2 ("Herbe sèche", Color) = (0.43,0.47,0.27,1)
        _ColForest ("Forêt", Color) = (0.18,0.29,0.14,1)
        _ColRock ("Roche", Color) = (0.50,0.48,0.45,1)
        _ColPeak ("Sommets", Color) = (0.91,0.92,0.95,1)
        _ColBeach ("Plage", Color) = (0.77,0.71,0.58,1)
        _L ("mer, limite roche, limite neige, forêts", Vector) = (18.9, 72, 96, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BF_Clouds.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _ColGrass, _ColGrass2, _ColForest, _ColRock, _ColPeak, _ColBeach, _L;
            CBUFFER_END
            float _BF_LandSink;       // en montant vers l'espace, le relief s'enfonce sous la surface de la planète
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 xz : TEXCOORD0; float2 h : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float4 d : TEXCOORD2; float cs : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 up = normalize(ws - _BF_Planet.xyz);
                ws -= up * (_BF_LandSink * (64.0 + max(0.0, v.h.x - 15.0)));
                o.ws = ws; o.n = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ws);
                o.d = float4(v.xz, v.h.x, ComputeFogFactor(o.positionCS.z));
                float2 cuv = (ws.xz + _BF_LightDirG.xz / max(_BF_LightDirG.y, 0.25) * max(_BF_CloudH.x - ws.y, 0.0)) * _BF_Cloud.y + _BF_Cloud.zw; float th = 1.0 - _BF_Cloud.x;
                o.cs = 1.0 - 0.55 * saturate((_BF_CloudH.x - ws.y) * 0.02) * _BF_LightDirG.w * (1.0 - _BF_SpaceG) * smoothstep(th - 0.02, th + _BF_CloudH.z + 0.10, SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, cuv, 1.0).r);
                return o;
            }
            float4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 xz = i.d.xy; float h = i.d.z;
                float3 N = normalize(i.n), up = normalize(i.ws - _BF_Planet.xyz);
                float3 toCam = _WorldSpaceCameraPos - i.ws; float dist = length(toCam);
                float n1 = BFC_S(xz * 0.0019 + 0.13).r, n2 = BFC_S(xz * 0.0117).g, n3 = BFC_S(xz * 0.067).g, n4 = BFC_S(xz * 0.29).g;
                float nearK = saturate(1.3 - dist / 260.0);
                n4 = lerp(0.5, n4, nearK);
                // relief de détail (collines boisées, rochers)
                float forest = smoothstep(0.47, 0.55, n1 * 0.68 + n2 * 0.34) * _L.w;
                float hd = n2 * 7.0 + n3 * (1.2 + forest * 3.2) + n4 * 0.35;
                float3 px = ddx(i.ws), py = ddy(i.ws), r1 = cross(py, N), r2 = cross(N, px); float det = dot(px, r1);
                float3 g = (ddx(hd) * r1 + ddy(hd) * r2) / (abs(det) < 1e-5 ? 1e-5 : det);
                float gl = length(g); g *= min(1.0, 0.8 / max(gl, 1e-4)) * saturate(1.5 - dist / 1300.0);
                float3 Nb = normalize(N - g * 0.75);
                float slope = dot(N, up);
                // matières
                float dry = saturate(n2 * 1.5 - 0.35 + (n1 - 0.5));
                float3 alb = lerp(_ColGrass.rgb, _ColGrass2.rgb, dry) * (0.72 + 0.34 * n3 + 0.26 * n4);
                float3 tree = _ColForest.rgb * (0.42 + 1.25 * n3 * n3 + 0.35 * n4);
                alb = lerp(alb, tree, forest * smoothstep(0.80, 0.90, slope + n3 * 0.06));
                float rock = max(smoothstep(0.90, 0.78, slope + (n3 - 0.5) * 0.16), smoothstep(_L.y - 9.0, _L.y + 7.0, h + (n2 - 0.5) * 26.0));
                float strata = 0.86 + 0.22 * sin(h * 0.9 + n3 * 5.0);
                alb = lerp(alb, _ColRock.rgb * (0.55 + 0.55 * n3 + 0.25 * n4) * strata, rock);
                float snow = smoothstep(_L.z - 6.0, _L.z + 22.0, h + (n2 - 0.5) * 46.0 + (n3 - 0.5) * 22.0 + (n1 - 0.5) * 30.0) * smoothstep(0.52, 0.72, slope + (n3 - 0.5) * 0.1);
                alb = lerp(alb, _ColPeak.rgb * (0.86 + 0.14 * n3), snow);
                alb = lerp(alb, _ColBeach.rgb * (0.82 + 0.3 * n4), smoothstep(_L.x + 1.9, _L.x + 0.5, h + (n3 - 0.5) * 0.9));
                // lumière
                Light sun = GetMainLight();
                float ndl = saturate((dot(Nb, sun.direction) + 0.10) / 1.10) * saturate(dot(up, sun.direction) * 6.0 + 0.6);
                float3 c = alb * (BFAMB(Nb) + sun.color * (ndl * i.cs));
                float hi = max(c.r, max(c.g, c.b)); if (hi > 0.58) c *= (0.58 + (hi - 0.58) / (1.0 + (hi - 0.58) * 2.1)) / hi;     // mêmes hautes lumières que les blocs
                c = MixFog(c, i.d.w);
                return float4(c, 1.0);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _ColGrass, _ColGrass2, _ColForest, _ColRock, _ColPeak, _ColBeach, _L;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            V vertDepth (A v) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half fragDepth (V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
    FallBack Off
}
