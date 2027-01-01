// CM/Backdrop (Backdrop2.cs, behind its switch): everything beyond the map that a camera on the ground looks at, in ONE mesh, one draw,
// no texture: far islands and old ruins at three depths, clouds with a body, a fall or two, birds, and the sky behind them. Colours, sky and sea
// come from CMBackdrop.hlsl.
// NORMAL, COLOR (sRGB; a 1 = a lit window or a pale crystal). UV0 by kind. UV1: x the air in front (one step for each depth), y a random
// number, z kind, w motion. UV2: the point a bird circles.
//   kind 0 rock, grass, stone. 1 falling water (UV0: across 0..1, u below the lip). 2 cloud (UV0.x: 0 at its foot .. 1 at its top; w: turn
//   round the map, radians a second). 3 the sky dome (around the camera). 4 a bird (UV0: how far this corner beats, its time; w: turn).
// It hides for cameras that only look down (the match camera, the minimap): there it costs one empty draw. Nothing is cut by the far
// plane. No shadows. Visual only.
Shader "CM/Backdrop"
{
    Properties
    {
        _Centre ("Middle Of The Map (world)", Vector) = (56, 0, -36, 0)
        _HideBelowDeg ("Hidden When The View's Top Looks Below (deg)", Float) = -12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Geometry+450" }

        Pass
        {
            Name "Backdrop"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Assets/_Game/Art/Shaders/CMTimeOfDay.hlsl"
            #include "Assets/_Game/Art/Shaders/CMBackdrop.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Centre;
                float _HideBelowDeg;
            CBUFFER_END

            struct A
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                float2 uv0        : TEXCOORD0;
                float4 uv1        : TEXCOORD1;
                float3 uv2        : TEXCOORD2;
            };

            struct V
            {
                float4 positionCS : SV_POSITION;
                float3 dir        : TEXCOORD0;   // from the camera
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                nointerpolation float4 data : TEXCOORD3;   // air, random, kind, -
                half3  air        : TEXCOORD4;   // the sky behind it
                half3  lit        : TEXCOORD5;
                half3  shade      : TEXCOORD6;
                half4  color      : COLOR;
            };

            float2 Turned(float2 p, float2 about, float a)
            {
                float s = sin(a), c = cos(a);
                float2 d = p - about;
                return about + float2(c * d.x - s * d.y, s * d.x + c * d.y);
            }

            float2 Bearing(float3 d) { return normalize(d.xz + float2(1e-4, 0.0)); }

            V Vert(A i)
            {
                V o;
                float kind = i.uv1.z, t = _CMAmbientTime;
                float3 cam = _WorldSpaceCameraPos, p = i.positionOS.xyz, n = i.normalOS;
                if (kind > 1.5 && kind < 2.5)
                {
                    p.xz = Turned(p.xz, _Centre.xz, t * i.uv1.w);
                    n.xz = Turned(n.xz, float2(0.0, 0.0), t * i.uv1.w);
                }
                else if (kind > 3.5)
                {
                    p.xz = Turned(p.xz, i.uv2.xz, t * i.uv1.w);
                    p.y += i.uv0.x * sin(t * 6.0 + i.uv0.y);
                    if (_CMAmbient.w > 0.7) p = i.uv2;   // they sleep at night
                }
                bool sky = kind > 2.5 && kind < 3.5;
                float3 rel = sky ? p : p - cam;
                float4 cs = TransformWorldToHClip(cam + rel);
                // Nothing out here is cut by the far plane: it lies just in front of the sky instead.
                #if UNITY_REVERSED_Z
                    cs.z = sky ? cs.w * 1e-5 : max(cs.z, cs.w * 2e-5);
                #else
                    cs.z = sky ? cs.w * (1.0 - 1e-5) : min(cs.z, cs.w * (1.0 - 2e-5));
                #endif
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float top = asin(clamp(fwd.y, -1.0, 1.0)) + atan(1.0 / max(1e-3, abs(UNITY_MATRIX_P[1][1])));
                bool hide = unity_OrthoParams.w > 0.5 || _ProjectionParams.z < 150.0 || top < radians(_HideBelowDeg);
                o.positionCS = hide ? float4(0.0, 0.0, -2.0, 1.0) : cs;
                o.dir = rel;
                o.normalWS = n;
                o.uv = i.uv0;
                o.data = i.uv1;
                o.color = half4(SRGBToLinear(i.color.rgb), i.color.a);
                half3 w = CMBdTime();
                float3 vd = normalize(rel);
                bool cloud = kind > 1.5 && kind < 2.5;
                float side = dot(Bearing(vd), Bearing(GetMainLight().direction));
                o.air = cloud ? CMBdSky(w, vd.y, side) : CMBdAir(w, vd.y, side);
                o.lit = cloud ? CMBdCloudLit(w) : CMBdSun(w);
                o.shade = cloud ? CMBdCloudShade(w) : CMBdShadow(w);
                return o;
            }

            half3 SkyPixel(float3 vd)
            {
                half3 w = CMBdTime();
                float3 l = GetMainLight().direction;
                float side = dot(Bearing(vd), Bearing(l)), e = vd.y;
                half3 c = 0.0h;
                if (e < 0.0)
                {
                    float dist = (_WorldSpaceCameraPos.y - _CMBackdrop.z) / max(0.002, -e);
                    c = CMBdSea(w, _WorldSpaceCameraPos.xz + vd.xz * dist, dist * length(vd.xz), side);
                }
                else
                {
                c = CMBdSky(w, e, side);
                // High thin cloud, combed by the wind.
                float2 q = vd.xz / (e + 0.22) * float2(1.5, 1.5) + _CMAmbientTime * 0.0016;
                q = float2(q.x * 0.9 + q.y * 0.5, q.y * 2.3 - q.x * 1.2);
                float n = CMBdNoise(q);
                if (_CMBackdrop.y > 0.5) n = n * 0.66 + CMBdNoise(q * 2.6 + 9.0) * 0.34;
                c = lerp(c, CMBdCloudLit(w), (half)(smoothstep(0.50, 0.86, n) * smoothstep(0.06, 0.30, e) * 0.30));
                // The light itself: no higher than 30 degrees, so that a standing player can find it. The sun by day, the moon by night.
                float up = radians(min(degrees(asin(saturate(l.y))), 30.0));
                float3 at = float3(Bearing(l) * cos(up), sin(up)).xzy;
                float d = dot(vd, at);
                half disc = (half)smoothstep(0.99895, 0.99915, d);
                c += CMBdGlow(w) * (half)(pow(saturate(d), 24.0) * 0.22);
                c = lerp(c, lerp(half3(1.0h, 0.97h, 0.88h), half3(0.80h, 0.84h, 0.92h), w.z), disc);
                [branch] if (_CMTodSky.x > 0.0 && e > 0.03)
                {
                    float2 g = vd.xz / (e + 0.35) * 60.0, cell = floor(g);
                    float hs = CMBdHash(cell);
                    if (hs > 0.94)
                    {
                        float2 in01 = float2(CMBdHash(cell + 17.3), CMBdHash(cell + 41.9)) * 0.7 + 0.15;
                        c += half3(0.86h, 0.90h, 1.0h) * (half)(saturate(1.0 - length(g - cell - in01) / 0.09) * smoothstep(0.05, 0.30, e) * _CMTodSky.x * 0.8 * (1.0 - disc));
                    }
                }
                }
                return c;
            }

            half4 Frag(V i) : SV_Target
            {
                float3 vd = normalize(i.dir);
                float kind = i.data.z;
                [branch] if (kind > 2.5 && kind < 3.5) return half4(SkyPixel(vd), 1.0h);

                float3 p = _WorldSpaceCameraPos + i.dir, n = normalize(i.normalWS), l = GetMainLight().direction;
                half air = (half)i.data.x;
                half3 c;
                if (kind > 1.5 && kind < 2.5)
                {
                    // Light comes round a cloud: a wide soft turn from the sun's side to the blue one, paler toward its top.
                    float lump = 0.0;
                    if (_CMBackdrop.y > 0.5) lump = (CMBdNoise(float2(dot(n.xz, float2(3.1, 2.3)) + i.data.y * 40.0, n.y * 4.0)) - 0.5) * 0.35;
                    float turn = dot(n, l) * 0.42 + n.y * 0.22 + i.uv.x * 0.34 + 0.16 + lump;
                    c = lerp(i.shade, i.lit, (half)(smoothstep(0.10, 0.42, turn) * 0.55 + smoothstep(0.42, 0.72, turn) * 0.45));
                    // Its edge dissolves into what is behind it, and its foot into the sea or the haze.
                    float rim = 1.0 - saturate(-dot(n, vd));
                    air = max(air, (half)(smoothstep(0.62, 1.0, rim) * 0.80));
                    air = max(air, (half)(smoothstep(0.30, 0.0, i.uv.x) * 0.85));
                }
                else if (kind > 0.5 && kind < 1.5)
                {
                    float s = CMBdNoise(float2(i.uv.x * 5.0 + i.data.y * 31.0, sqrt(i.uv.y + 0.3) * 1.6 - _CMAmbientTime * 0.9));
                    c = lerp(half3(0.34h, 0.50h, 0.72h), half3(0.78h, 0.87h, 0.95h), (half)smoothstep(0.30, 0.70, s)) * lerp(i.shade, i.lit, 0.8h) * (1.0h - 0.5h * (half)smoothstep(0.5, 1.0, _CMAmbient.w));   // no beacon at night
                }
                else
                {
                    c = i.color.rgb;
                    if (_CMBackdrop.y > 0.5 && air < 0.6h && kind < 0.5) c *= (half)(0.86 + 0.28 * CMBdNoise(float2(dot(p.xz, float2(0.21, 0.17)), p.y * 0.85)));   // beds in the rock
                    float turn = dot(n, l);
                    c *= lerp(i.shade, i.lit, (half)(smoothstep(-0.10, 0.10, turn) * 0.5 + smoothstep(0.28, 0.46, turn) * 0.5));
                    c += i.color.rgb * i.shade * (half)(saturate(-n.y) * 0.30);   // the clouds throw light up at it
                    half grey = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                    c = lerp(half3(grey, grey, grey), c, 0.94h);
                    half night = (half)smoothstep(0.2, 0.7, _CMAmbient.w);
                    c = lerp(c, i.color.rgb, step(0.5h, i.color.a) * (0.25h + 0.60h * night));   // windows and crystals, when it gets dark
                }
                // The sea of cloud lies round the foot of everything.
                half foot = (half)smoothstep(-4.0, -11.0, p.y);
                c = lerp(c, i.air, air);
                return half4(lerp(c, lerp(i.air, CMBdCloudLit(CMBdTime()), 0.25h), foot * 0.9h), 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
