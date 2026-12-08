// A painted hazard label on a kit part (settings-screen plan Task 17, design 13.2, owner 2026-12-08): caution
// yellow, a black border, diagonal black stripes at both ends, and black lettering from _LabelMap (R = ink),
// on a quad laid 0.3 mm proud of the part. The paint chips through to whatever is under it (the quad is
// blended, so a chip shows the part's own worn gunmetal): KitWorn's kind of value-noise fbm, in the label's
// own metres (UV x _LabelSize, so a scaled quad doesn't stretch it), more toward the label's edges and
// corners, offset per renderer (MeshRenderer.SetShaderUserValue) so copies chip differently, and as far as
// the kit's one wear setting (_KitWear, from KitLook) says: no wear, no chips. Static: nothing animates.
// URP Lit PBR; transparent queue (no depth prepass to agree with), casts no shadow (it is paint).
Shader "IronLiturgy/KitLabel"
{
    Properties
    {
        [NoScaleOffset] _LabelMap ("Lettering (R = ink)", 2D) = "black" {}
        _LabelSize ("Label Size (metres, xy)", Vector) = (0.24, 0.032, 0, 0)
        _PaintColor ("Paint", Color) = (0.86, 0.62, 0.06, 1)
        _InkColor ("Ink", Color) = (0.03, 0.028, 0.025, 1)
        _Border ("Border Width (m)", Float) = 0.0015
        _StripeEnd ("Striped End Length (m)", Float) = 0.035
        _StripePeriod ("Stripe Period (m)", Float) = 0.012
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
        _ChipAmount ("Chip Amount", Range(0, 1.5)) = 1
        _FaceChip ("Chips Away From The Edges", Range(0, 1)) = 0.62
        _EdgeBand ("Edge Wear Band (m)", Float) = 0.007
        _NoiseScale ("Noise Frequency (per metre)", Float) = 380
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _LabelSize;
        half4 _PaintColor;
        half4 _InkColor;
        float _Border;
        float _StripeEnd;
        float _StripePeriod;
        half _Smoothness;
        half _ChipAmount;
        half _FaceChip;
        float _EdgeBand;
        float _NoiseScale;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_LabelMap);
            SAMPLER(sampler_LabelMap);
            half _KitWear;   // KitLook's global (0 when none has run: a clean label)

            static const float NoiseContrast = 2.6;   // as KitWorn

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 4);
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion : TEXCOORD5;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ---- KitWorn's noise (3D value noise, four-octave fbm that fades octaves finer than a pixel) ----
            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                float x00 = lerp(Hash13(i), Hash13(i + float3(1, 0, 0)), u.x);
                float x10 = lerp(Hash13(i + float3(0, 1, 0)), Hash13(i + float3(1, 1, 0)), u.x);
                float x01 = lerp(Hash13(i + float3(0, 0, 1)), Hash13(i + float3(1, 0, 1)), u.x);
                float x11 = lerp(Hash13(i + float3(0, 1, 1)), Hash13(i + float3(1, 1, 1)), u.x);
                return lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z);
            }

            float Fbm(float3 p, float fw)
            {
                float sum = 0.0;
                float amp = 0.5;
                [unroll] for (int o = 0; o < 4; o++)
                {
                    float keep = saturate(1.5 - 2.0 * fw);
                    sum += amp * lerp(0.5, ValueNoise(p), keep);
                    p = p * 2.03 + 17.17;
                    fw *= 2.03;
                    amp *= 0.5;
                }
                return sum / 0.9375;
            }

            float3 SeedOffset()
            {
                uint s = unity_RendererUserValue;
                return float3(s & 1023u, (s >> 10) & 1023u, (s >> 20) & 1023u) * 7.31;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = nrm.normalWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH4(pos.positionWS, output.normalWS, GetWorldSpaceNormalizeViewDir(pos.positionWS), output.vertexSH, output.probeOcclusion);
                return output;
            }

            // 1 inside [0, w) of a repeating band, antialiased.
            float Band(float x, float period, float w)
            {
                float f = frac(x / period) * period;
                float aa = max(fwidth(x), 1e-6);
                return smoothstep(0.0, aa, f) * (1.0 - smoothstep(w - aa, w + aa, f));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 size = _LabelSize.xy;
                float2 m = input.uv * size;                      // metres from the label's corner
                float2 toEdge2 = min(m, size - m);
                float toEdge = min(toEdge2.x, toEdge2.y);
                float aa = max(fwidth(toEdge), 1e-6);

                // The art: border, striped ends (a black bar closing each), the lettering.
                half ink = (half)SAMPLE_TEXTURE2D(_LabelMap, sampler_LabelMap, input.uv).r;
                half border = (half)(1.0 - smoothstep(_Border - aa, _Border + aa, toEdge));
                float endDist = toEdge2.x;                       // from the nearer end
                half inEnd = (half)(1.0 - smoothstep(_StripeEnd - aa, _StripeEnd + aa, endDist));
                half closer = (half)(smoothstep(_StripeEnd - aa, _StripeEnd + aa, endDist) * (1.0 - smoothstep(_StripeEnd + _Border - aa, _StripeEnd + _Border + aa, endDist)));
                half stripe = (half)Band(m.x + m.y, _StripePeriod, _StripePeriod * 0.5) * inEnd;
                half black = saturate(max(max(ink, border), max(stripe, closer)));

                // Chips: worn through to the part beneath, most along the edges and corners.
                float3 p = float3(m, 0.0) * _NoiseScale + SeedOffset();
                float fw = length(fwidth(p));
                float n = saturate((Fbm(p, fw) - 0.5) * NoiseContrast + 0.5);
                float edgeWear = saturate(1.0 - toEdge / _EdgeBand);
                float chip = n * lerp(_FaceChip, 1.0, edgeWear * edgeWear);
                float threshold = 1.0 - _KitWear * _ChipAmount;
                float caa = max(fwidth(chip), 1e-4);
                half kept = _KitWear * _ChipAmount > 0.0 ? (half)(1.0 - smoothstep(threshold - caa, threshold + caa, chip)) : 1.0h;
                // A scuffed rim round each chip, and the paint a little uneven.
                half rim = (half)(smoothstep(threshold - 0.08, threshold - caa, chip)) * (_KitWear > 0.0 ? 1.0h : 0.0h);
                float mottle = Fbm(p * 0.21 + 13.7, fw * 0.21);

                half3 albedo = lerp(_PaintColor.rgb, _InkColor.rgb, black);
                albedo *= (half)(0.86 + 0.24 * mottle);
                albedo = lerp(albedo, albedo * 0.55h, rim * 0.6h);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0.0h;
                surface.smoothness = _Smoothness * (half)(0.8 + 0.4 * mottle);
                surface.occlusion = 1.0h;
                surface.alpha = kept;
                surface.normalTS = half3(0, 0, 1);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = NormalizeNormalPerPixel(input.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            #if !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                #ifdef USE_APV_PROBE_OCCLUSION
                    float4 probeOcclusion = input.probeOcclusion;
                #else
                    float4 probeOcclusion = 0;
                #endif
                inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS),
                    inputData.normalWS, inputData.viewDirectionWS, input.positionCS.xy, probeOcclusion, inputData.shadowMask);
            #else
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
            #endif

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = kept;
                return color;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
