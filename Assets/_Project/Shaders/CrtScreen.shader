// The settings screen's CRT look (owner's look ruling 2026-12-05: gothic CRT terminals, amber).
// One shader, two uses, chosen by _Mode:
//   0 Phosphor: the tube's face behind the text (opaque). A dark base with a faint phosphor haze, darker
//     toward the corners, fine scanlines, a grain re-drawn _GrainRate times a second, and a soft bright
//     band rolling slowly up.
//   1 Overlay: a transparent sheet just in front of the text: dark scanlines and dark corners, so the
//     lines cut through the text as on a tube, and a faint, slow, uneven flicker (_Flicker: the most it
//     darkens), so the letters flicker with the glass. Task 12 (owner 2026-12-06): faint, never a strobe.
// The face is found from object-space position (_Rect: centre x, y and width, height in the mesh's own
// metres), so the mesh's UVs (the kit's mask atlas) are not needed. No per-frame script: the roll runs
// on _Time. Works with single-pass instanced stereo.
Shader "IronLiturgy/CrtScreen"
{
    Properties
    {
        [Enum(Phosphor, 0, Overlay, 1)] _Mode ("Mode", Float) = 0
        _Color ("Phosphor colour", Color) = (1, 0.62, 0.16, 1)
        _Base ("Base (tube off)", Color) = (0.012, 0.010, 0.008, 1)
        _Rect ("Face centre xy, size zw (object metres)", Vector) = (0, 0, 0.15, 0.17)
        _Haze ("Haze", Range(0, 0.3)) = 0.07
        _Vignette ("Corner darkening", Range(0, 1)) = 0.55
        _ScanPeriod ("Scanline period (metres)", Float) = 0.0016
        _ScanDepth ("Scanline depth", Range(0, 1)) = 0.35
        _Grain ("Grain", Range(0, 0.1)) = 0.025
        _GrainRate ("Grain re-draws per second", Float) = 20
        _Flicker ("Flicker (most darkening)", Range(0, 0.1)) = 0
        _RollSpeed ("Roll speed (faces per second)", Float) = 0.06
        _RollStrength ("Roll band strength", Range(0, 0.2)) = 0.05
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Toggle] _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                half4 _Color;
                half4 _Base;
                float4 _Rect;
                half _Haze;
                half _Vignette;
                float _ScanPeriod;
                half _ScanDepth;
                half _Grain;
                float _GrainRate;
                half _Flicker;
                float _RollSpeed;
                half _RollStrength;
                float _SrcBlend;
                float _DstBlend;
                float _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 face : TEXCOORD0;   // object-space x, y of the face, metres
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.face = input.positionOS.xy;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // A slow, uneven wobble in 0..1: three unrelated sines (about 0.8, 2.2 and 3.9 Hz).
            half Flicker(float t)
            {
                half n = 0.5 + 0.3 * sin(t * 5.1) + 0.15 * sin(t * 13.7 + 1.3) + 0.05 * sin(t * 24.3 + 4.1);
                return saturate(n);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = (input.face - _Rect.xy) / _Rect.zw + 0.5;

                // Corners: darker with the square of the distance from the middle (aspect kept).
                float2 c = (uv - 0.5) * float2(_Rect.z / _Rect.w, 1.0) * 2.0;
                half corner = saturate(dot(c, c) * 0.5);

                // Scanlines, faded out where they would be finer than the screen's pixels (no moire).
                float y = input.face.y / _ScanPeriod;
                float fw = fwidth(y);
                half stripe = (0.5 + 0.5 * cos(y * 6.2831853)) * saturate(1.0 - fw * 1.5);

                if (_Mode > 0.5)
                {
                    half a = saturate(_ScanDepth * stripe + _Vignette * corner * 0.8 + _Flicker * Flicker(_Time.y));
                    return half4(0, 0, 0, a);
                }

                float seed = floor(_Time.y * _GrainRate);
                float2 jump = frac(seed * float2(0.1373, 0.7311)) * 97.0;
                half grain = (Hash(floor(input.face / 0.0007) + jump) - 0.5) * _Grain;
                float band = frac(uv.y - _Time.y * _RollSpeed) - 0.5;
                half roll = _RollStrength * exp(-band * band * 60.0);
                half glow = (_Haze + roll + grain) * (1.0 - _Vignette * corner) * (1.0 - _Flicker * Flicker(_Time.y));
                half3 col = _Base.rgb + _Color.rgb * max(glow, 0) * (1.0 - _ScanDepth * 0.5 * stripe);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
