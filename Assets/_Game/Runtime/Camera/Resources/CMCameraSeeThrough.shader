// DG-20 see-through silhouette (Runtime/Camera/SeeThrough.cs draws the player's renderers with it while he is covered): one flat
// shape in his team colour with a thin Warm Cream line round it, only where something ELSE hides him. Three passes, drawn in turn
// over all his renderers:
//   0 OwnBody  marks (stencil bit 1, no colour) where he is seen, a few pixels wider than he is, so the arm behind his chest or the
//              foot behind his outline is never taken for hidden: that is what turned him into a cyan scribble at a pillar.
//   1 Fill     the hidden pixels that are not marked, each once (it marks what it paints), so limbs do not pile up on each other
//   2 Edge     the same a little wider, round the fill
// ZWrite Off: the world's depth is untouched. View only.
Shader "CM/CameraSeeThrough"
{
    Properties
    {
        _Color ("Team Colour", Color) = (0.086, 0.78, 0.851, 1)
        _RimColor ("Rim Colour", Color) = (0.969, 0.941, 0.898, 1)
        _Fade ("Fade", Range(0, 1)) = 1
        _Solid ("How Solid The Fill Is", Range(0, 1)) = 0.62
        _StripePx ("Stripe Period (px)", Float) = 8
        _OwnNear ("His Depth Is Laid Nearer (PlayerOnTop)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        HLSLINCLUDE
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half4 _RimColor;
            half _Fade;
            half _Solid;
            float _StripePx;
            float _OwnNear;
        CBUFFER_END
        #include "Assets/_Game/Art/Shaders/CMOwnNear.hlsl"

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // The body, px wider all round on the screen (at 1080p).
        float4 Wider(Attributes input, float px)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            float3 ws = TransformObjectToWorld(input.positionOS.xyz);
            float4 cs = CMOwnNear(TransformWorldToHClip(ws), ws, _OwnNear);   // where his body was drawn, or it would hide him from himself
            float2 n = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(input.normalOS)).xy;
            n.x *= _ScreenParams.x / _ScreenParams.y;
            n *= rcp(max(length(n), 1e-4));
            cs.xy += n * (px * _ScreenParams.y / 1080.0) * 2.0 / _ScreenParams.xy * cs.w;
            return cs;
        }
        ENDHLSL

        Pass
        {
            Name "OwnBody"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest LEqual
            ZWrite Off
            Cull Off
            Offset -1, -1
            ColorMask 0
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(Attributes input) : SV_POSITION { return Wider(input, 4.5); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Fill"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Greater
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp NotEqual Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(Attributes input) : SV_POSITION { return Wider(input, 0.0); }
            half4 frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                half stripe = frac((positionCS.x + positionCS.y) / max(_StripePx, 2.0)) < 0.5 ? 1.0h : 0.86h;
                return half4(_Color.rgb * stripe, _Solid * _Fade);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Edge"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Greater
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp NotEqual Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(Attributes input) : SV_POSITION { return Wider(input, 2.0); }
            half4 frag() : SV_Target { return half4(_RimColor.rgb, 0.85h * _Fade); }
            ENDHLSL
        }
    }
    Fallback Off
}
