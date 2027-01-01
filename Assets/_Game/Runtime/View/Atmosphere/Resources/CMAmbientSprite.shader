// CM/AmbientSprite (arena night life 1, 2026-11-13): the soft ambient sprites, one combined mesh per material and
// animated entirely here (one draw each, no CPU per frame). Corner in POSITION.xy (-1..1), UV1 (seed, kind, a, b),
// UV2 (anchor world x, y, z, size), UV3 (kind parameters). Kinds:
//   0 cloud wisp: a flat toon puff lying in the void below the islands, drifting +x (UV3: wrap min x, wrap range,
//     speed u/s, unused); top and underside tones of the bible's cloud sea (#F7F9F6 / #BFD6E2), graded and fogged.
//   1 waterfall mist: a camera-facing puff rising and fading below a waterfall lip (cycle 4 s).
//   2 firefly: a 2 to 3 px warm dot with a faint halo wandering around an edge tree; blinks. x _CMAmbient.y.
//   3 lantern halo: a warm glow at a lantern or torch head; flickers. x _CMAmbient.z.
//   4 light pool: a warm ground pool under a lantern (flat, soft). x _CMAmbient.z.
//   World around arena 1:
//   5 cloud bank: a big, slow kind-0 puff lying on the cloud sea (UV3 as kind 0). Kinds 0 and 5 get a moonlit rim at
//     night (a warm one at dusk): the rim colour of the time-of-day preset on the puff's edge.
//   6 far lightning (additive): a flash inside the cloud sea, a short zig-zag bolt and a soft glow, about every 6 to 13 s
//     per bolt, night only (stars above 0.5).
//   7 wind streak: a thin pale stroke drifting with the wind (+x) in the void below the island tops, fading in and out.
//   8 drip: a water drop falling from a hanging-root tip, a 2.4 s cycle.
//   Water and light (only made while it is on; kinds 0 and 5 are soft then too):
//   9 spray where a fall pours over (UV3: x z the way it pours, half width). 10 the bank of mist at a fall's foot.
//   11 a leaf or a mote sinking past the island's edge (UV3: how far down, how far with the wind, turning, hue).
//   12 falling water: one of CM_WL_FALL_ROWS pieces of a fall's strip (seed: which piece, size: how far it falls; UV3: x z the way it
//   pours, half width, which fall).
// Alpha kinds: 0, 1, 5, 7 to 12. Additive kinds: 2, 3, 4, 6.
// Alpha-blended material: kinds 0 and 1; additive material: kinds 2, 3 and 4 (_SrcBlend / _DstBlend). No outline
// (ink is for solids, never light). Motion time: _CMAmbientTime (AmbientLife.Clock). Visual only.
Shader "CM/AmbientSprite"
{
    Properties
    {
        _FogColor ("Height Fog Colour", Color) = (0.705882, 0.854902, 0.933333, 1)
        _FogTop ("Height Fog Top (y)", Float) = -3.5
        _FogBottom ("Height Fog Full (y)", Float) = -12
        _WarmColor ("Warm Light", Color) = (1, 0.784314, 0.470588, 1)
        _FireflyColor ("Firefly", Color) = (1, 0.92549, 0.658824, 1)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-40" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Sprite"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Assets/_Game/Art/Shaders/CMTimeOfDay.hlsl"
            #include "Assets/_Game/Art/Shaders/CMWaterLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                float _FogTop;
                float _FogBottom;
                half4 _WarmColor;
                half4 _FireflyColor;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            float4 _CMAmbient;
            float _CMAmbientTime;
            float4 _CMBackdrop;   // Backdrop2: x 1 = on

            struct A
            {
                float4 positionOS : POSITION;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                float4 uv3 : TEXCOORD3;
            };

            struct V
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                nointerpolation float4 data : TEXCOORD2;   // kind, intensity, seed, spray: how far along / leaf: hue
            };

            V Vert(A i)
            {
                V o;
                float t = _CMAmbientTime;
                float kind = i.uv1.y, seed = i.uv1.x;
                float3 P = i.uv2.xyz;
                float size = i.uv2.w;
                float2 q = i.positionOS.xy;
                float intensity = 1.0, extra = 0.0, nearer = 0.0;   // nearer: u towards the camera in depth only, so no rock cuts a soft sprite into facets
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 w;
                if (kind < 0.5 || (kind > 4.5 && kind < 5.5))
                {
                    // Cloud wisp (and cloud bank): flat, drifting +x, wrapping over the map with a fade at both ends.
                    float u = frac((P.x - i.uv3.x + t * i.uv3.z) / max(1.0, i.uv3.y));
                    P.x = i.uv3.x + u * i.uv3.y;
                    intensity = saturate(min(u, 1.0 - u) * i.uv3.y / 14.0);
                    if (_CMBackdrop.x > 0.5) intensity *= smoothstep(9.0, 16.0, _WorldSpaceCameraPos.y);   // flat cards: only for a camera high above (Backdrop2)
                    w = P + float3(q.x * size, 0.0, q.y * size * 0.62);
                }
                else if (kind < 1.5)
                {
                    // Mist: rises 1.8 u and grows while it fades, a 4 s cycle per puff.
                    float c = frac(t * 0.25 + seed);
                    P += float3(sin(seed * 50.0) * 0.4, c * 1.8, cos(seed * 70.0) * 0.4);
                    float s = size * (0.6 + c * 0.8);
                    intensity = sin(3.14159 * c) * 0.55;
                    w = P + (right * q.x + up * q.y) * s;
                }
                else if (kind < 2.5)
                {
                    // Firefly: wanders around its anchor, blinks.
                    P += float3(sin(t * 0.37 + seed * 7.0) * 0.9, sin(t * 0.53 + seed * 3.0) * 0.35, cos(t * 0.29 + seed * 5.0) * 0.9);
                    float b = sin(t * (0.9 + frac(seed * 13.0)) + seed * 20.0) * 0.5 + 0.5;
                    intensity = smoothstep(0.25, 0.9, b) * _CMAmbient.y;
                    w = P + (right * q.x + up * q.y) * size;
                }
                else if (kind < 3.5)
                {
                    // Lantern halo: flickers a little.
                    intensity = (0.85 + 0.15 * sin(t * 7.0 + seed * 30.0)) * _CMAmbient.z;
                    w = P + (right * q.x + up * q.y) * size;
                }
                else if (kind < 4.5)
                {
                    // Light pool on the ground under a lantern.
                    intensity = (0.92 + 0.08 * sin(t * 5.0 + seed * 30.0)) * _CMAmbient.z;
                    w = P + float3(q.x * size, 0.02, q.y * size);
                }
                else if (kind < 6.5)
                {
                    // Far lightning: two quick pulses once per period; flat on the cloud sea.
                    float period = 6.0 + 7.0 * frac(seed * 7.31);
                    float ph = frac(t / period + seed);
                    float e = max(saturate(1.0 - abs(ph - 0.006) / 0.006), 0.7 * saturate(1.0 - abs(ph - 0.026) / 0.005));
                    intensity = e * saturate((_CMTodSky.x - 0.5) * 2.0);
                    w = P + float3(q.x * size, 0.0, q.y * size);
                }
                else if (kind < 7.5)
                {
                    // Wind streak: drifts +x and wraps; each fades in and out on its own slow cycle; a slight curl.
                    float u = frac((P.x - i.uv3.x + t * i.uv3.z) / max(1.0, i.uv3.y));
                    P.x = i.uv3.x + u * i.uv3.y;
                    float c = frac(t * 0.11 + seed * 3.7);
                    intensity = sin(3.14159 * c) * saturate(min(u, 1.0 - u) * i.uv3.y / 10.0);
                    w = P + float3(q.x * size, 0.0, q.y * size * 0.035 + sin(q.x * 2.4 + seed * 10.0 + t * 0.6) * size * 0.07);
                }
                else if (kind > 8.5 && kind < 9.5)
                {
                    float c = frac(t * 0.85 + seed);
                    extra = c;
                    P += float3(i.uv3.x, 0.0, i.uv3.y) * (0.18 + 0.75 * c) + float3(i.uv3.y, 0.0, -i.uv3.x) * (i.uv3.z * (frac(seed * 7.7) * 2.0 - 1.0));
                    P.y += 0.10 + 0.55 * c - 1.30 * c * c;
                    intensity = sin(3.14159 * c) * 0.60;
                    nearer = 0.5;
                    w = P + (right * q.x + up * q.y) * (size * (0.6 + 0.9 * c));
                }
                else if (kind > 9.5 && kind < 10.5)
                {
                    bool bank = i.uv3.x > 0.5;   // the cloud the fall ends in: always there, it only breathes
                    float c = bank ? 0.5 + 0.06 * sin(t * 0.35 + seed * 20.0) : frac(t * 0.13 + seed);
                    nearer = bank ? 2.4 : 1.6;
                    extra = c;
                    P += right * (sin(seed * 50.0) * 0.28) + float3(0.0, bank ? 0.0 : c * 0.9, 0.0);   // about the water's own foot, and wider than high
                    intensity = bank ? 1.0 : sin(3.14159 * c) * 0.62;
                    w = P + (right * (q.x * 1.35) + up * (q.y * 0.80)) * (size * (0.75 + 0.45 * c));
                }
                else if (kind > 11.5)
                {
                    float down = (seed + 0.5 - 0.5 * q.y) / CM_WL_FALL_ROWS;   // 0 where it wells up .. 1 at its end
                    q.y = down * (1.0 + CM_WL_FALL_LEAD) - CM_WL_FALL_LEAD;
                    w = CMWlFallAt(P, i.uv3.xy, i.uv3.z, size, q.x, q.y, right);
                    nearer = 0.9 * smoothstep(0.15, 0.5, q.y);   // on the ground and over the lip it lies where it is
                    extra = i.uv3.w;
                }
                else if (kind > 10.5)
                {
                    // Never above where it starts, and it starts under the lowest ground: it cannot come between the camera and a fighter.
                    float c = frac(t / (9.0 + 6.0 * frac(seed * 5.3)) + seed), a = t * i.uv3.z + seed * 40.0;
                    extra = i.uv3.w;
                    P += float3(0.8, 0.0, 0.6) * (i.uv3.y * c) + float3(sin(a * 0.7), 0.0, cos(a * 0.9)) * 0.22;
                    P.y -= i.uv3.x * c;
                    intensity = saturate(c * 8.0) * saturate((1.0 - c) * 4.0);
                    float2 s = float2(q.x * (0.35 + 0.65 * abs(cos(a))), q.y), d = float2(sin(a * 0.5), cos(a * 0.5));
                    w = P + (right * (s.x * d.y + s.y * d.x) + up * (s.y * d.y - s.x * d.x)) * size;
                }
                else
                {
                    // Drip: falls about 3 u with gravity from the root tip, then starts again.
                    float c = frac(t * 0.42 + seed);
                    P.y -= c * c * 3.2;
                    intensity = step(c, 0.85) * saturate(c * 12.0);
                    w = P + (right * q.x + up * q.y * 1.8) * size;
                }
                // Nothing to draw: collapse the quad (no fill cost in Day for the night-only kinds).
                if (intensity <= 0.001) w = P;
                o.positionWS = w;
                o.positionCS = TransformWorldToHClip(w);
                if (nearer > 0.0)
                {
                    float3 eye = _WorldSpaceCameraPos - w;
                    float far = length(eye);
                    float4 n = TransformWorldToHClip(w + eye * (min(nearer, 0.5 * far) / max(far, 1e-3)));
                    o.positionCS.z = n.z / n.w * o.positionCS.w;
                }
                o.uv = q;
                o.data = float4(kind, intensity, seed, extra);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float kind = i.data.x, k = i.data.y;
                float2 q = i.uv;
                float r = length(q);
                if (kind < 0.5 || (kind > 4.5 && kind < 5.5))
                {
                    [branch] if (_CMWaterLight.x > 0.5)
                    {
                        half2 puff = CMWlPuff(q, i.data.z);
                        half3 s = CMTodGrade(lerp(half3(0.560h, 0.745h, 0.860h), half3(0.930h, 0.960h, 0.965h), smoothstep(0.20h, 0.85h, puff.x)), 1.0h, 0.0h);
                        float sf = saturate((_FogTop - i.positionWS.y) / max(1e-3, _FogTop - _FogBottom)) * (kind > 4.5 ? 0.55 : 0.45);
                        s = lerp(s, CMTodFogColor(_FogColor.rgb, i.positionWS, 0.0h), sf);
                        s = lerp(s, (half3)_CMTodRim.rgb, puff.x * saturate((half)_CMTodSky.y) * 0.35h);
                        return half4(s, puff.y * 0.86h * k);
                    }
                    // Toon puff: the union of four discs, a hard edge, the lower part in the underside tone.
                    float d = min(min(length(q - float2(-0.45, 0.05)) - 0.48, length(q - float2(0.08, 0.18)) - 0.58),
                                  min(length(q - float2(0.52, -0.02)) - 0.42, length(q - float2(0.0, -0.22)) - 0.50));
                    half inside = saturate(-d * 40.0);
                    half under = step(q.y, -0.30 + 0.12 * sin(q.x * 5.0));
                    half3 c = SRGBToLinear(lerp(half3(0.969, 0.976, 0.965), half3(0.749, 0.839, 0.886), under));
                    c = CMTodGrade(c, under > 0.5h ? 0.5h : 1.0h, 0.0h);
                    float f = saturate((_FogTop - i.positionWS.y) / max(1e-3, _FogTop - _FogBottom)) * (kind > 4.5 ? 0.6 : 0.75);
                    c = lerp(c, CMTodFogColor(_FogColor.rgb, i.positionWS, 0.0h), f);
                    // Moonlit (dusk: sunlit) rim on the upper edge of the puff, in the preset's rim colour.
                    half rim = step(-0.075, d) * step(-0.02, q.y + 0.1) * saturate((half)_CMTodSky.y);
                    c = lerp(c, (half3)_CMTodRim.rgb * 1.1h, rim * 0.75h);
                    return half4(c, inside * (kind > 4.5 ? 0.95 : 0.9) * k);
                }
                if (kind > 5.5 && kind < 6.5)
                {
                    // Lightning: soft glow plus a zig-zag core across the quad.
                    half glowL = saturate(1.0 - r);
                    float seed = i.data.z;
                    float path = 0.22 * sin(q.y * 7.0 + seed * 20.0) + 0.09 * sign(sin(q.y * 19.0 + seed * 9.0));
                    half core = saturate(1.0 - abs(q.x - path) / 0.045) * step(abs(q.y), 0.75);
                    return half4(half3(0.80, 0.85, 1.0), saturate(glowL * glowL * 0.55 + core) * k);
                }
                if (kind > 6.5 && kind < 7.5)
                {
                    // Wind streak: a tapered lens, pale and graded with the time of day.
                    half lens = saturate(1.0 - abs(q.y) / max(0.05, 1.0 - q.x * q.x));
                    half3 c = CMTodGrade(SRGBToLinear(half3(0.97, 0.98, 1.0)), 1.0h, 0.0h);
                    return half4(c, lens * 0.38 * k);
                }
                if (kind > 11.5)
                {
                    half4 water = CMWlFall(q.x, q.y, i.data.w);
                    water.rgb = CMTodGrade(water.rgb, 1.0h, 0.0h);
                    return water;
                }
                if (kind > 8.5)
                {
                    if (kind > 10.5) return half4(CMTodGrade(CMWlLeafColour(i.data.w), 1.0h, 0.0h), CMWlLeaf(q, i.data.w) * 0.9h * k);
                    half mist = kind > 9.5 ? 1.0h : 0.0h;
                    [branch] if (mist > 0.5h && k > 0.9h)
                    {
                        half2 bank = CMWlPuff(q, i.data.z);
                        return half4(CMTodGrade(lerp(half3(0.600h, 0.770h, 0.880h), half3(0.880h, 0.940h, 0.970h), smoothstep(0.10h, 0.75h, bank.x)), 1.0h, 0.0h), saturate(bank.y * 1.5h));
                    }
                    return half4(CMTodGrade(lerp(half3(0.870h, 0.960h, 1.000h), half3(0.760h, 0.890h, 0.955h), mist), 1.0h, 0.0h), saturate(CMWlSpray(q, i.data.z, i.data.w, mist)) * k);
                }
                if (kind > 7.5)
                {
                    half3 c = CMTodGrade(SRGBToLinear(half3(0.77, 0.89, 0.96)), 1.0h, 0.0h);
                    return half4(c, saturate((1.0 - r) * 3.0) * 0.85 * k);
                }
                if (kind < 1.5)
                {
                    half a = saturate(1.0 - r);
                    half3 c = CMTodGrade(SRGBToLinear(half3(0.95, 0.97, 0.98)), 1.0h, 0.0h);
                    return half4(c, a * a * k);
                }
                if (kind < 2.5)
                {
                    // Core about a third of the quad, faint halo to the rim.
                    half core = saturate((0.32 - r) * 12.0);
                    half halo = saturate(1.0 - r);
                    return half4(_FireflyColor.rgb, saturate(core + halo * halo * 0.35) * k);
                }
                half fall = saturate(1.0 - r);
                fall = fall * fall;
                return half4(_WarmColor.rgb, fall * (kind < 3.5 ? 0.75 : 0.32) * k);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
