// CM/ResultFigure: the fighter who turns on the results page (Runtime/Menus/ResultStage.cs), and nothing else. A match never draws it.
// CM/Toon is made for a fighter a hand high seen from above: three flat bands, one light, a line in the team's colour. This one is drawn
// a metre high on the screen, so it is lit like the approved picture: rounded shading, a warm key light from the upper left that casts
// his shadow on himself, two lights from behind, a weak fill, a cool sky, and a thin dark line.
// The four lights belong to the page, not to the scene: ResultFigureLook hands them over as globals, with the shadow pictures of the
// first three side by side in one texture (pass "FigureShadow", drawn by hand just before his camera).
Shader "CM/ResultFigure"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Colour (alpha: 0 fixed, 0.5 team cloth, 1 team light)", 2D) = "white" {}
        _TeamCloth ("Team Cloth", Color) = (0.164706, 0.584314, 0.682353, 1)
        _TeamGlow ("Team Glow", Color) = (0.309804, 0.890196, 0.941176, 1)
        _DefaultCloth ("Painted Cloth", Color) = (0.164706, 0.584314, 0.682353, 1)
        _DefaultGlow ("Painted Glow", Color) = (0.309804, 0.890196, 0.941176, 1)
        _InkColor ("Line", Color) = (0.113725, 0.078431, 0.086275, 1)
        _InkMetres ("Line Width (metres)", Range(0, 0.02)) = 0.0055
        _Swap ("Repaint In The Team Colours", Range(0, 1)) = 0
        _CrystalRed ("Painted Blue Crystals In Red (the red Miner)", Range(0, 1)) = 0
        _Lamp ("The Alpha Says How Much Each Point Shines", Range(0, 1)) = 0
        _Shine ("How Much Light The Lamp Gives Now", Range(-0.3, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _TeamCloth;
            half4 _TeamGlow;
            half4 _DefaultCloth;
            half4 _DefaultGlow;
            half4 _InkColor;
            float _InkMetres;
            half _Swap;
            half _CrystalRed;
            half _Lamp;
            half _Shine;
        CBUFFER_END

        #define CM_LIGHTS 4
        #define CM_SHADOWS 3
        float4 _CMFigureLight[CM_LIGHTS];          // xyz: toward the light, world; w: 1 when it has a shadow picture
        float4 _CMFigureLightColour[CM_LIGHTS];    // linear, 1 = white paint facing it comes out white
        float4 _CMFigureSky;                       // linear
        // the box round him each shadow picture covers: its middle, and its right, up and depth axes over half its size
        float4 _CMFigureCentre;                    // w: pixels along one side of a shadow picture
        float4 _CMFigureRight[CM_SHADOWS];
        float4 _CMFigureUp[CM_SHADOWS];
        float4 _CMFigureDepth[CM_SHADOWS];
        float _CMFigureShadowOn;                   // 0 until the pictures are drawn: then nothing is in shadow

        // Place in shadow picture i: x, y from -1 to 1, z from 0 (nearest the light) to 1.
        float3 CMShadowPlace(float3 positionWS, int i)
        {
            float3 p = positionWS - _CMFigureCentre.xyz;
            return float3(dot(p, _CMFigureRight[i].xyz), dot(p, _CMFigureUp[i].xyz), dot(p, _CMFigureDepth[i].xyz) * 0.5 + 0.5);
        }
        ENDHLSL

        Pass
        {
            Name "Figure"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FigureVertex
            #pragma fragment FigureFragment

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D_FLOAT(_CMFigureShadow);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings FigureVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            // The team's colour at the brightness it is painted in; the same rule as CMToonSwap (CMToonCommon.hlsl).
            half3 CMSwap(half3 srgb, half3 targetLinear, half3 paintedLinear)
            {
                half3 target = LinearToSRGB(targetLinear);
                half3 painted = LinearToSRGB(paintedLinear);
                half k = max(srgb.r, max(srgb.g, srgb.b)) / max(1e-4h, max(painted.r, max(painted.g, painted.b)));
                return saturate(target * k);
            }

            // The same rule as CMToonCrystalRed (CMToonCommon.hlsl).
            half3 CMCrystalRed(half3 srgb)
            {
                if (srgb.b < srgb.r + 0.18h || srgb.b < srgb.g * 0.98h || srgb.b < 0.5h) return srgb;
                return half3(srgb.b, lerp(srgb.r, srgb.g, 0.15h), lerp(srgb.r, srgb.g, 0.19h));
            }

            // How much of light i reaches this point: 16 samples with a soft edge of about three pixels of the picture.
            float CMLit(float3 positionWS, float3 normalWS, float facing, int i)
            {
                float size = _CMFigureCentre.w;
                float texel = 2.0 / (size * length(_CMFigureRight[i].xyz));                       // metres
                float3 q = CMShadowPlace(positionWS + normalWS * (texel * (1.0 + 2.0 * (1.0 - facing))), i);
                if (max(abs(q.x), abs(q.y)) > 0.99) return 1.0;
                float2 t = (q.xy * 0.5 + 0.5) * size - 0.5;
                float2 whole = floor(t), f = t - whole;
                float near = q.z - 0.0015, sum = 0.0;
                for (int y = -1; y <= 2; y++)
                {
                    float wy = y < 0 ? 1.0 - f.y : (y > 1 ? f.y : 1.0);
                    for (int x = -1; x <= 2; x++)
                    {
                        float wx = x < 0 ? 1.0 - f.x : (x > 1 ? f.x : 1.0);
                        float2 at = clamp(whole + float2(x, y), 0.0, size - 1.0);
                        float seen = LOAD_TEXTURE2D(_CMFigureShadow, int2(at.x + i * size, at.y)).r;
                        sum += wx * wy * (near <= seen ? 1.0 : 0.0);
                    }
                }
                return sum / 9.0;
            }

            float4 FigureFragment(Varyings input) : SV_Target
            {
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 srgb = LinearToSRGB(paint.rgb);
                half cloth = saturate(paint.a * 2.0h), glow = saturate(paint.a * 2.0h - 1.0h) * (1.0h - _Lamp);
                half3 c = lerp(srgb, CMSwap(srgb, _TeamCloth.rgb, _DefaultCloth.rgb), cloth * _Swap);
                c = lerp(c, CMSwap(srgb, _TeamGlow.rgb, _DefaultGlow.rgb), glow * _Swap);
                if (_CrystalRed > 0.5h && cloth < 0.4h) c = CMCrystalRed(srgb);
                float3 albedo = SRGBToLinear(c);

                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetCameraPositionWS() - input.positionWS);
                float nv = max(dot(n, v), 1e-3);
                const float a2 = 0.2687, f0 = 0.024;                                              // roughness 0.72, the kit's paint
                float3 light = _CMFigureSky.rgb;
                float3 shine = _CMFigureSky.rgb * f0;
                [loop] for (int i = 0; i < CM_LIGHTS; i++)
                {
                    float3 l = _CMFigureLight[i].xyz;
                    float nl = dot(n, l);
                    if (nl <= 0.0) continue;
                    float lit = 1.0;
                    [branch] if (_CMFigureLight[i].w * _CMFigureShadowOn > 0.5) lit = CMLit(input.positionWS, n, nl, min(i, CM_SHADOWS - 1));
                    float3 e = _CMFigureLightColour[i].rgb * (nl * lit);
                    float3 h = normalize(l + v);
                    float nh = saturate(dot(n, h)), lh = saturate(dot(l, h));
                    float d = nh * nh * (a2 - 1.0) + 1.0;
                    float vis = 0.5 / max(nl * sqrt(nv * nv * (1.0 - a2) + a2) + nv * sqrt(nl * nl * (1.0 - a2) + a2), 1e-4);
                    float f = f0 + (1.0 - f0) * pow(1.0 - lh, 5.0);
                    light += e;
                    shine += e * (a2 / (d * d) * vis * f);
                }
                float3 lin = albedo * max(lerp(light, max(light, 1.0), glow) + paint.a * _Lamp * _Shine, 0.0) + shine;
                // nothing burns out: above 0.7 the brightest channel bends toward 1 and never reaches it; the hue stays
                float top = max(lin.r, max(lin.g, lin.b));
                if (top > 0.7) lin *= (1.0 - 0.3 * exp(-(top - 0.7) / 0.3)) / top;
                return float4(lin, 1.0);
            }
            ENDHLSL
        }

        // The line: his own shell turned inside out and pushed out by a fixed width in metres, as in the approved picture. TANGENT holds the
        // averaged direction of every point (ArtImportPostprocessor); vertex code 3 (lids, brows, eyes) and 2 (glows of the match model)
        // carry no line.
        Pass
        {
            Name "Line"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LineVertex
            #pragma fragment LineFragment

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 tangentOS  : TANGENT;
                half4  color      : COLOR;
            };

            float4 LineVertex(Attributes input) : SV_POSITION
            {
                int code = (int)round(input.color.a * 8.0h);
                float width = (code == 2 || code == 3) ? 0.0 : _InkMetres;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 outward = TransformObjectToWorldDir(input.tangentOS.xyz, false);
                positionWS += outward / max(length(outward), 1e-5) * width;
                return TransformWorldToHClip(positionWS);
            }

            half4 LineFragment() : SV_Target
            {
                return half4(_InkColor.rgb, 1.0h);
            }
            ENDHLSL
        }

        // How far each point is from light _CMFigureTile, 0 to 1, into its own square of the shadow texture (the viewport). The places are
        // written the way LOAD_TEXTURE2D reads them back: row 0 is y = -1 on every graphics API.
        Pass
        {
            Name "FigureShadow"
            Tags { "LightMode" = "FigureShadow" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment

            float _CMFigureTile;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float  depth      : TEXCOORD0;
            };

            Varyings ShadowVertex(float4 positionOS : POSITION)
            {
                Varyings output;
                float3 q = CMShadowPlace(TransformObjectToWorld(positionOS.xyz), (int)_CMFigureTile);
                output.depth = q.z;
            #if UNITY_UV_STARTS_AT_TOP
                q.y = -q.y;
            #endif
            #if UNITY_REVERSED_Z
                q.z = 1.0 - q.z;
            #else
                q.z = q.z * 2.0 - 1.0;
            #endif
                output.positionCS = float4(q, 1.0);
                return output;
            }

            float4 ShadowFragment(Varyings input) : SV_Target
            {
                return float4(input.depth, 0.0, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
