// Flat-colour unlit mark for the aim HUD. ZTest is a material setting: Always for the marks in
// the world (reticle, gaze dot, lock brackets), so terrain and the cockpit never hide them; LessEqual
// for the marks on the canopy glass, so the pilot's hands still pass in front of them.
// Works with single-pass instanced stereo.
Shader "IronLiturgy/HudMark"
{
    Properties
    {
        _Color ("Colour", Color) = (0.45, 1, 0.55, 1)
        // Scales the alpha: the windscreen HUD paints one phosphor colour on every mark (a property block), so a
        // faint mark (the gaze box, the gaze dot) keeps its faintness here.
        _Fade ("Fade", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test", Float) = 8
        // The windscreen HUD (cockpit move plan Task 1b) draws only inside the front window's stencil mask.
        _StencilRef ("Stencil Ref", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comp", Float) = 8
        // The windscreen HUD adds light (SrcAlpha, One); the default blends (SrcAlpha, OneMinusSrcAlpha).
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            ZTest [_ZTest]
            Stencil { Ref [_StencilRef] Comp [_StencilComp] }
            ZWrite Off
            Cull Off
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Fade;
                float _ZTest;
                float _SrcBlend;
                float _DstBlend;
                float _StencilRef;
                float _StencilComp;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 c = _Color;
                c.a *= _Fade;
                return c;
            }
            ENDHLSL
        }
    }
}
