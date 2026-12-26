// 해 질 녘 하늘: 세 가지 색 그라디언트 + 해 둘레 빛 + 납작한 구름 띠.
Shader "Gukmul/DuskSky"
{
    Properties
    {
        [HDR] _Horizon ("지평선", Color) = (1.0, 0.56, 0.30, 1)
        _Middle ("가운데", Color) = (0.80, 0.40, 0.48, 1)
        _Top ("꼭대기", Color) = (0.17, 0.17, 0.40, 1)
        [HDR] _Sun ("해 둘레 빛", Color) = (1.6, 0.85, 0.40, 1)
        _CloudLit ("구름 밝은 쪽", Color) = (1.0, 0.66, 0.50, 1)
        _CloudAmount ("구름 양", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Horizon, _Middle, _Top, _Sun, _CloudLit;
                half _CloudAmount;
            CBUFFER_END
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.dir = i.pos.xyz;
                return o;
            }
            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = saturate(d.y);
                half3 c = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0.0, 0.22, h));
                c = lerp(c, _Top.rgb, smoothstep(0.14, 0.62, h));
                float toSun = saturate(dot(d, normalize(_MainLightPosition.xyz)));
                float2 p = d.xz / (d.y + 0.12) * float2(1.1, 2.6);
                float n = noise(p) * 0.55 + noise(p * 2.3 + 7) * 0.3 + noise(p * 5.1) * 0.15;
                float cloud = smoothstep(1 - _CloudAmount, 1.12 - _CloudAmount, n + 0.12) * smoothstep(0.03, 0.14, d.y);
                c = lerp(c, lerp(_Middle.rgb * 0.8, _CloudLit.rgb, saturate(0.35 + toSun * 0.8)), cloud * 0.65);
                c += _Sun.rgb * (pow(toSun, 6) * 0.22 + pow(toSun, 60) * 0.45 + smoothstep(0.9985, 0.9992, toSun) * 2);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
