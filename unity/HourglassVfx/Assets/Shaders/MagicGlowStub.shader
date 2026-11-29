// Stand-in for the game's "Shader Graphs/MagicGlow" (the shader graph its magic circles use), with the same name and
// the same property names, so materials authored here carry the values the game's shader reads. At runtime the mod
// rebuilds each of these materials from one of the game's own MagicGlow materials (keeping its noise textures) and
// copies these values over; this stub only renders when that template isn't found, and in the Unity preview.
// Look: mask (_diffuse alpha) tinted with _Color, plus _Emmision alpha times HDR _EmmisionColor, broken up by a cheap
// animated value noise (the game uses two noise textures for this).
Shader "Shader Graphs/MagicGlow"
{
    Properties
    {
        _diffuse ("Diffuse mask", 2D) = "white" {}
        _Emmision ("Emission mask", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HDR] _EmmisionColor ("Emission Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission (URP)", Color) = (0, 0, 0, 1)
        _alpha ("Alpha", Range(0, 1)) = 1
        _AnimateSpeed ("Animate Speed", Float) = 0
        _AnimateEmmisionSpeed ("Animate Emission Speed", Vector) = (0, 0, 0, 0)
        _NoiseScale ("Noise Scale", Float) = 0
        _Contrast ("Contrast", Float) = 1
        _MinGlobalAlpha ("Min Global Alpha", Float) = 1
        _DarkGlow ("Dark Glow", Color) = (0.09, 0, 1, 0)
        _DarkSmoothStep ("Dark Smooth Step", Vector) = (0.05, 0.2, 0, 0)
        _DarkCorruption ("Dark Corruption", Float) = 0
        _Freezestrenght ("Freeze Strength", Float) = 0
        _UseCustomNoise ("Use Custom Noise", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_diffuse); SAMPLER(sampler_diffuse);
            TEXTURE2D(_Emmision); SAMPLER(sampler_Emmision);
            CBUFFER_START(UnityPerMaterial)
                float4 _diffuse_ST, _Emmision_ST;
                half4 _Color, _BaseColor, _EmmisionColor, _EmissionColor, _DarkGlow;
                float4 _AnimateEmmisionSpeed, _DarkSmoothStep;
                half _alpha, _AnimateSpeed, _NoiseScale, _Contrast, _MinGlobalAlpha, _DarkCorruption, _Freezestrenght, _UseCustomNoise;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                o.world = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.uv = i.uv;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            half4 frag(V i) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_diffuse, sampler_diffuse, TRANSFORM_TEX(i.uv, _diffuse)).a;
                half emask = SAMPLE_TEXTURE2D(_Emmision, sampler_Emmision, TRANSFORM_TEX(i.uv, _Emmision)).a;
                float t = _Time.y * (0.6 + _AnimateSpeed);
                float n = vnoise(i.world.xz * (2.5 + _NoiseScale) + float2(t, -t * 0.7)) * 0.6 + vnoise(i.world.xz * 7 - t) * 0.4;
                n = saturate((n - 0.5) * max(_Contrast, 0.01) + 0.5);
                half3 rgb = _Color.rgb * mask + _EmmisionColor.rgb * emask * (0.65 + 0.7 * n);
                half a = saturate(max(mask, emask) * _Color.a * _alpha * (0.85 + 0.3 * n));
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
