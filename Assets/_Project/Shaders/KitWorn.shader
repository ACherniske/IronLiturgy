// Worn gunmetal for the control kit (plan 2026-11-29 control kit, Task 2; design 6.2).
// URP Lit PBR (UniversalFragmentPBR). The only texture is the shared mask atlas KitMasks.png, read
// with UV0: R = edge (where paint chips), G = cavity (where dirt collects). The rest is noise made
// here, in the part's own object space, so the wear stays put while the mech walks and a switch
// flips; the renderer's shader user value (MeshRenderer.SetShaderUserValue) offsets the noise so two
// copies of a part don't wear alike.
//   Chips: where edge x noise rises above 1 - _KitWear * _ChipAmount the coat wears through, first to
//          a primer rim (_PrimerWidth wide), then to the bare layer under it (_Bare*). On paint the
//          bare layer is steel; on brass and rubber it is the polished layer, with no primer rim.
//   Grime: darkens and roughens where cavity x noise x _KitGrime is high; rubbed edges stay clean.
// Wear and grime are static: globals set once by KitLook, never driven by input.
// Works with single-pass instanced stereo and the SRP Batcher.
Shader "IronLiturgy/KitWorn"
{
    Properties
    {
        [MainColor] _BaseColor ("Coat", Color) = (0.22, 0.235, 0.255, 1)
        _Metallic ("Coat Metallic", Range(0, 1)) = 0.25
        _Smoothness ("Coat Smoothness", Range(0, 1)) = 0.52
        _BareColor ("Bare (worn through)", Color) = (0.82, 0.825, 0.835, 1)
        _BareMetallic ("Bare Metallic", Range(0, 1)) = 1
        _BareSmoothness ("Bare Smoothness", Range(0, 1)) = 0.62
        _PrimerColor ("Primer", Color) = (0.49, 0.27, 0.2, 1)
        _PrimerWidth ("Primer Rim Width", Range(0, 0.2)) = 0.05
        _ChipAmount ("Chip Amount", Range(0, 1)) = 1
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        [NoScaleOffset] _KitMasks ("Mask Atlas (R edge, G cavity)", 2D) = "black" {}
        _NoiseScale ("Noise Frequency (per metre)", Float) = 900
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    // Every pass declares the same per-material buffer: the SRP Batcher needs it.
    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half _Metallic;
        half _Smoothness;
        half4 _BareColor;
        half _BareMetallic;
        half _BareSmoothness;
        half4 _PrimerColor;
        half _PrimerWidth;
        half _ChipAmount;
        half4 _EmissionColor;
        float _NoiseScale;
        // Unused here; URP's shadow and depth passes name them when alpha test is on (it never is).
        float4 _BaseMap_ST;
        half _Cutoff;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_KitMasks);
            SAMPLER(sampler_KitMasks);
            // Globals from KitLook (0 when no KitLook has run: clean parts).
            half _KitWear;
            half _KitGrime;

            // Kit-wide wear style (one look for every part).
            static const half EdgeGain = 1.8h;
            static const float NoiseContrast = 2.6;
            static const half3 GrimeColor = half3(0.085h, 0.072h, 0.055h); // linear dusty brown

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
                float3 positionOS : TEXCOORD3;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD4; // x fog, yzw per-vertex additional lights
            #else
                half fogFactor : TEXCOORD4;
            #endif
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion : TEXCOORD6;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ---- noise: 3D value noise and fbm, all ALU (the atlas is the only texture) ----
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
                float n000 = Hash13(i);
                float n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0));
                float n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1));
                float n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1));
                float n111 = Hash13(i + float3(1, 1, 1));
                float x00 = lerp(n000, n100, u.x);
                float x10 = lerp(n010, n110, u.x);
                float x01 = lerp(n001, n101, u.x);
                float x11 = lerp(n011, n111, u.x);
                return lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z);
            }

            // Four octaves, normalised to 0..1 around 0.5. fw = noise cells per pixel at the first
            // octave: an octave finer than about half a pixel fades to its mean (0.5) instead of
            // sparkling and crawling as the head moves (Phase A review 3).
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

            // Per-renderer offset so copies of a part wear differently (0 = no offset).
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
                output.positionOS = input.positionOS.xyz;
                output.normalWS = nrm.normalWS;
                output.uv = input.uv;
                half fog = ComputeFogFactor(pos.positionCS.z);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fog, VertexLighting(pos.positionWS, nrm.normalWS));
            #else
                output.fogFactor = fog;
            #endif
                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH4(pos.positionWS, output.normalWS, GetWorldSpaceNormalizeViewDir(pos.positionWS), output.vertexSH, output.probeOcclusion);
                return output;
            }

            void Frag(Varyings input, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half2 masks = SAMPLE_TEXTURE2D(_KitMasks, sampler_KitMasks, input.uv).rg;
                // Soft outer edges bake at about 0.4: the gain lets them chip too, before the faces do.
                half edge = saturate(masks.r * EdgeGain);
                half cavity = masks.g;

                // fbm bunches around 0.5; stretch it to use the whole 0..1 so the chip edge is ragged.
                float3 p = input.positionOS * _NoiseScale + SeedOffset();
                float fw = length(fwidth(p));
                float chipNoise = saturate((Fbm(p, fw) - 0.5) * NoiseContrast + 0.5);
                float grimeNoise = saturate((Fbm(p * 0.23 + 41.7, fw * 0.23) - 0.5) * NoiseContrast + 0.5);

                // Chips: wear through the coat to the primer rim, then to the bare layer.
                float chip = edge * chipNoise;
                float threshold = 1.0 - _KitWear * _ChipAmount;
                float aa = max(fwidth(chip), 1e-4);
                half primer = (half)smoothstep(threshold - _PrimerWidth - aa, threshold - _PrimerWidth + aa, chip);
                half bare = (half)smoothstep(threshold - aa, threshold + aa, chip);
                // No wear at all means no chips, whatever the noise says.
                half worn = _KitWear * _ChipAmount > 0.0 ? 1.0h : 0.0h;
                primer *= worn;
                bare *= worn;

                half3 albedo = _BaseColor.rgb;
                half metallic = _Metallic;
                half smoothness = _Smoothness * (0.9h + 0.2h * (half)grimeNoise);
                albedo = lerp(albedo, _PrimerColor.rgb, primer);
                metallic = lerp(metallic, 0.0h, primer);
                smoothness = lerp(smoothness, 0.3h, primer);
                albedo = lerp(albedo, _BareColor.rgb, bare);
                metallic = lerp(metallic, _BareMetallic, bare);
                smoothness = lerp(smoothness, _BareSmoothness, bare);

                // Grime: dusty, matte dirt in the cavities (lighter than the dark paint, darker than
                // steel and brass); rubbed edges stay clean.
                half grime = saturate(cavity * (half)(0.5 + grimeNoise) * _KitGrime * 2.0h * (1.0h - edge));
                albedo = lerp(albedo, GrimeColor, grime * 0.85h);
                metallic = lerp(metallic, 0.0h, grime);
                smoothness = lerp(smoothness, 0.12h, grime);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = metallic;
                surface.smoothness = smoothness;
                surface.occlusion = 1.0h - 0.5h * cavity;
                surface.emission = _EmissionColor.rgb;
                surface.alpha = 1.0h;
                surface.normalTS = half3(0, 0, 1);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = NormalizeNormalPerPixel(input.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
            #else
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
            #endif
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
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
            #endif

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1.0h;
                outColor = color;
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
