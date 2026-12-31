// The Builder's preview as a ghost of the real block (GhostBlock.cs). Three materials of this one shader on the same mesh, in queue
// order, so a face never lies over another face of the same ghost:
//   _Part 0 : the depth of its nearest faces only (no colour)
//   _Part 1 : those faces in one flat colour with the block's own light and dark, see-through
//   _Part 2 : the ink line, the same hull as the blocks have (direction UV3, weight UV4.x, a width in screen pixels). The faces' depth
//             hides all of it but the rim.
Shader "CM/GhostBlock"
{
    Properties
    {
        _Color ("Colour (alpha = how solid)", Color) = (1, 1, 1, 0.4)
        _Part ("Part", Float) = 1
        _LinePx ("Line width (px at 1080)", Float) = 2
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
        _Mask ("Colour Mask", Float) = 15
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "GhostBlock"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest LEqual
            ZWrite [_ZWrite]
            Cull [_Cull]
            ColorMask [_Mask]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Part;
                float _LinePx;
                float _Cull;
                float _ZWrite;
                float _Mask;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float3 lineOS : TEXCOORD3; float2 weight : TEXCOORD4; };
            struct Varyings { float4 positionCS : SV_POSITION; half shade : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(i.normalOS);
                // top light, two sides darker, and the light and dark of the stone itself, so it is this block and not a box
                half stone = dot(i.color.rgb, half3(0.30h, 0.59h, 0.11h));
                o.shade = (half)(0.66 + 0.28 * saturate(n.y) + 0.10 * n.x) * (0.75h + 0.45h * stone);
                if (_Part > 1.5)
                {
                    float2 d = mul((float3x3)GetWorldToHClipMatrix(), TransformObjectToWorldDir(i.lineOS, true)).xy;
                    float len = length(d);
                    if (len > 1e-6)
                    {
                        d *= _LinePx * saturate(i.weight.x) * 2.0 / 1080.0 / len;
                        d.x *= _ScreenParams.y / _ScreenParams.x;
                        o.positionCS.xy += d * o.positionCS.w;
                    }
                }
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(_Color.rgb * (_Part > 1.5 ? 1.0h : i.shade), _Color.a);
            }
            ENDHLSL
        }
    }
}
