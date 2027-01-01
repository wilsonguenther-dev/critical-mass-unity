// CM/WorldGround (environment kit v3 "CM_Ground", 2026-11-12): the island ground of the dressed world, to the kit README
// spec. World-space xz (sim frame: x east, z = -Unity z), domain-warped by 2D value noise (scale 0.55, +-0.14 u).
// Grass: Voronoi F1 at scale 0.4 (mean cell 2.5 u), cell hash -> three greens, a 1 px seam on the cell edges (fwidth,
// constant on screen), value x (1 + 0.04 sin(2 pi G / 8 + 6 noise(0.07))). Dirt mixed by the field's B, the ledge shadow
// 55% of A toward #6F9A3E. Paving: path half-width w = 1.6 + 0.6 noise(0.18); a flagstone cell (Voronoi scale 1.0) is
// paved when the field's R at the CELL's feature point is below w - 0.5 and a 0.33-scale noise is under 0.6 (grass breaks
// through), three tones, 5% of cells dirt, grout lines; kerbstones (Voronoi scale 2.0) where w - 0.5 < R(feature) < w.
// Lighting: flat, cast shadows only (shadow = colour x 0.66 mixed 12% toward Void Navy). No outline, no fog (y >= 0).
// The field texture (_FieldTex, 4 texels per unit, RGBA half: R path distance, G feature distance, B dirt, A ledge
// shadow) is baked from the Sim grid by WorldField.Bake; _FieldRect = (x0, z0, width, height) in sim units.
// World reactions (2026-11-12): the ground paint texture (_CMPaintTex, global) is mixed over the colour.
// World finish (demo/world-look): keyword _PAINTED draws the ground from paint tiles (CMWorldGroundPaint.hlsl); without it the
// ground is the one described above, to the pixel. WorldView sets the keyword and the tiles (WorldFinish.BindGround).
Shader "CM/WorldGround"
{
    Properties
    {
        _FieldTex ("Field (R path, G feature, B dirt, A ledge shadow)", 2D) = "black" {}
        _FieldRect ("Field rect (sim x0, z0, w, h)", Vector) = (0, 0, 112, 72)
        _ShadowTint ("Shadow Tint (Void Navy)", Color) = (0.094118, 0.137255, 0.231373, 1)
        [NoScaleOffset] _GrassTex ("Grass paint (a blade height)", 2D) = "gray" {}
        [NoScaleOffset] _StoneTex ("Paving paint (a joint distance)", 2D) = "gray" {}
        [NoScaleOffset] _StoneIdTex ("Paving stones (which of the 64)", 2D) = "gray" {}
        [NoScaleOffset] _DirtTex ("Dirt paint", 2D) = "gray" {}
        [NoScaleOffset] _ContactTex ("Contact shade (ContactShade.cs)", 2D) = "black" {}
        _ContactAmount ("Contact shade on", Float) = 0
        _PoolAmount ("Painted pools on (GroundMarks.cs)", Float) = 0
        _Polish2 ("Second polish on (WorldPolish2.cs)", Float) = 0
        _P2Court ("Yard islands (sim x, z, radius; mirrored)", Vector) = (0, 0, 0, 0)
        _P2Garden ("Garden islands", Vector) = (0, 0, 0, 0)
        _P2TrackN ("Cart track islands, north", Vector) = (0, 0, 0, 0)
        _P2TrackS ("Cart track islands, south", Vector) = (0, 0, 0, 0)
        _P2Fight ("Calmer stone round the hill", Vector) = (0, 0, 0, 0)
        _P2FightEgg ("Calmer stone round the egg", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _FieldRect;
            float4 _FieldTex_ST;
            half4 _ShadowTint;
            half _ContactAmount;
            half _PoolAmount;
            half _Polish2;
            float4 _P2Court;
            float4 _P2Garden;
            float4 _P2TrackN;
            float4 _P2TrackS;
            float4 _P2Fight;
            float4 _P2FightEgg;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_local_fragment _ _PAINTED
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            // Arena night life 1: the time-of-day grade (all globals 0 = Day).
            #include "CMTimeOfDay.hlsl"
            #include "CMWaterLight.hlsl"
            TEXTURE2D(_FieldTex);
            SAMPLER(sampler_FieldTex);
            // World finish 4: where things meet the ground, 0..1, on the same rectangle as the field (WorldView keeps it up to date).
            TEXTURE2D(_ContactTex);
            SAMPLER(sampler_ContactTex);
            // Ground paint (world reactions, GroundPaint.cs): blood, scorch, cracks and footprints stamped once into a
            // linear RGBA8 texture over the map. RGB colour, A remaining life (1 at the stamp, falling linearly to 0);
            // the mark is fully shown until 30% of its life is left, then fades. _CMPaintRect = (sim x0, z0, 1/w, 1/h),
            // all 0 (never set) = no paint.
            TEXTURE2D(_CMPaintTex);
            SAMPLER(sampler_CMPaintTex);
            float4 _CMPaintRect;
            // What the match has left on the ground (GroundPaint.cs, CMBattleMarks.hlsl).
            TEXTURE2D(_CMWearTex);
            SAMPLER(sampler_CMWearTex);
            #include "CMBattleMarks.hlsl"

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half2 air : TEXCOORD1; };

            V Vert(A i)
            {
                V o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.air = CMWlAir(o.positionWS);
                return o;
            }

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float2 Hash22(float2 p) { float n = Hash21(p); return float2(n, Hash21(p + n + 17.17)); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }
            // Voronoi F1 with the distance to the cell border (two-pass); cell id, feature point (same space as x).
            void Voronoi(float2 x, out float2 cellId, out float2 feature, out float edge)
            {
                float2 n = floor(x), f = frac(x), mg = 0, mr = 0;
                float md = 8.0;
                [unroll] for (int j = -1; j <= 1; j++)
                [unroll] for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 r = g + Hash22(n + g) - f;
                    float d = dot(r, r);
                    if (d < md) { md = d; mr = r; mg = g; }
                }
                md = 8.0;
                [unroll] for (int j2 = -2; j2 <= 2; j2++)
                [unroll] for (int i2 = -2; i2 <= 2; i2++)
                {
                    float2 g = mg + float2(i2, j2);
                    float2 r = g + Hash22(n + g) - f;
                    float2 dr = r - mr;
                    if (dot(dr, dr) > 1e-5) md = min(md, dot(0.5 * (mr + r), normalize(dr)));
                }
                cellId = n + mg;
                feature = x + mr;
                edge = md;
            }
            float4 Field(float2 sim)
            {
                float2 uv = (sim - _FieldRect.xy) / _FieldRect.zw;
                return SAMPLE_TEXTURE2D_LOD(_FieldTex, sampler_FieldTex, uv, 0);
            }
            half3 Hex(float r, float g, float b) { return SRGBToLinear(half3(r, g, b) / 255.0); }
        #if defined(_PAINTED)
            TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);
            TEXTURE2D(_StoneTex); SAMPLER(sampler_StoneTex);
            TEXTURE2D(_StoneIdTex); SAMPLER(sampler_StoneIdTex);
            TEXTURE2D(_DirtTex); SAMPLER(sampler_DirtTex);
            // How wide one screen pixel is on the ground, u (the sum of both directions of a turned camera, brought back to one).
            float CMPixel(float2 sim) { float2 w = fwidth(sim); return 0.32 * (w.x + w.y); }
            #include "CMWorldGroundPaint.hlsl"
        #endif
            half3 Pick3(float h, half3 a, half3 b, half3 c) { return h < 0.3333 ? a : (h < 0.6667 ? b : c); }

            #include "CMCorrupt.hlsl"
            #include "CMGroundMarks.hlsl"

            half4 Frag(V i) : SV_Target
            {
                float2 sim = float2(i.positionWS.x, -i.positionWS.z);
            #if defined(_PAINTED)
                CMGroundPaint painted = CMPaintGround(sim);
                half3 col = painted.flatColor;
            #else
                float2 q = sim + (float2(VNoise(sim * 0.55), VNoise(sim * 0.55 + 31.7)) - 0.5) * 0.28;
                float4 F = Field(q);

                // Grass cells (scale 0.4) with a constant 1 px seam.
                float2 gid, gfeat; float gedge;
                Voronoi(q * 0.4, gid, gfeat, gedge);
                float gedgeU = gedge / 0.4;
                half3 col = Pick3(Hash21(gid), Hex(0xAC, 0xCB, 0x56), Hex(0xA3, 0xC1, 0x50), Hex(0x96, 0xB2, 0x49));
                float seamW = max(0.008, fwidth(gedgeU));
                col = gedgeU < seamW ? Hex(0x7E, 0x9A, 0x3F) : col;
                col *= 1.0 + 0.04 * sin(6.2831853 * F.g / 8.0 + 6.0 * VNoise(q * 0.07));
                // Dirt edge (map quality pass, arena-night-life-1): the dirt mask follows the 1 u sim tiles, which read as a
                // staircase at the gameplay camera. Warp the lookup about half a tile and cut it crisp (toon edge, about
                // 0.1 u wide). Visual only; one extra field sample and three value-noise taps per ground pixel.
                float2 dq = sim + (float2(VNoise(sim * 0.9 + 11.3), VNoise(sim * 0.9 + 57.1)) - 0.5) * 1.1;
                float dirt = smoothstep(0.38, 0.62, Field(dq).b + (VNoise(sim * 2.3) - 0.5) * 0.35);
                col = lerp(col, Hex(0xD3, 0x9A, 0x5C), dirt);
                col = lerp(col, Hex(0x6F, 0x9A, 0x3E), 0.55 * saturate(F.a));

                // Flagstones (scale 1.0): paved by the path distance at the cell's feature point.
                float2 fid, ffeat; float fedge;
                Voronoi(q, fid, ffeat, fedge);
                float wf = 1.6 + 0.6 * VNoise(ffeat * 0.18);
                float rf = Field(ffeat).r;
                if (rf < wf - 0.5 && VNoise(ffeat * 0.33) < 0.6)
                {
                    float h = Hash21(fid + 7.0);
                    half3 stone = Pick3(frac(h * 7.31), Hex(0xE6, 0xC5, 0x97), Hex(0xD8, 0xB7, 0x8C), Hex(0xEB, 0xD2, 0xA6));
                    stone = h < 0.05 ? Hex(0xD3, 0x9A, 0x5C) : stone;
                    col = fedge < max(0.045, fwidth(fedge)) ? Hex(0xA0, 0x8A, 0x68) : stone;
                }
                else
                {
                    // Kerbstones (scale 2.0) along the path edge band.
                    float2 kid, kfeat; float kedge;
                    Voronoi(q * 2.0, kid, kfeat, kedge);
                    float2 kf = kfeat / 2.0;
                    float wk = 1.6 + 0.6 * VNoise(kf * 0.18);
                    float rk = Field(kf).r;
                    if (rk > wk - 0.5 && rk < wk)
                    {
                        half3 kerb = Pick3(Hash21(kid + 3.0), Hex(0xC9, 0xAD, 0x84), Hex(0xBD, 0xA0, 0x78), Hex(0xD6, 0xBA, 0x90));
                        col = kedge / 2.0 < max(0.03, fwidth(kedge / 2.0)) ? Hex(0x8C, 0x75, 0x56) : kerb;
                    }
                }

            #endif

                // Ground paint over the ground colour (before the shadow, so marks in shade darken with the ground).
                if (_CMPaintRect.z > 0.0)
                {
                    float2 puv = (sim - _CMPaintRect.xy) * _CMPaintRect.zw;
                #if UNITY_UV_STARTS_AT_TOP
                    puv.y = 1.0 - puv.y;
                #endif
                    half4 paint = SAMPLE_TEXTURE2D_LOD(_CMPaintTex, sampler_CMPaintTex, puv, 0);
                    col = lerp(col, paint.rgb, saturate(paint.a / 0.3h));
                }

                // b15 world look: the ground grade (paving and seams toward the grass value, the ground a band under the fighters).
                col = CMTodGroundGrade(col);
            #if defined(_PAINTED)
                col *= painted.paint;
            #endif
                [branch] if (_CMWearRect.z > 0.0)
                {
                    half4 left = SAMPLE_TEXTURE2D_LOD(_CMWearTex, sampler_CMWearTex, (sim - _CMWearRect.xy) * _CMWearRect.zw, 0);
                #if defined(_PAINTED)
                    [branch] if (CMAnyMark(left)) col = CMBattleGround(col, sim, left, painted.blade, painted.earth, painted.soil, 0.0h, 1.0h);
                #else
                    [branch] if (CMAnyMark(left)) col = CMBattleGround(col, sim, left, 0.5h, step(col.r * 1.02h, col.g), half3(1.0h, 1.0h, 1.0h), 0.0h, 1.0h);
                #endif
                }

                [branch] if (_CMSpoilt.w + _CMStain.w > 0.0)
                {
                    half spoilt = CMSpoiltShare(i.positionWS.xz), stain = CMStainShare(i.positionWS.xz);
                    [branch] if (spoilt + stain > 0.01h) col = CMCorruptGround(col, sim, spoilt, stain, _Time.y, _Polish2);
                }
                half2 lamp = half2(0.0h, 0.0h);
                half dry = 1.0h;   // water takes little of a lamp's colour, so it stays slate blue beside a brazier
                [branch] if (_ContactAmount + _PoolAmount > 0.0h)
                {
                    half4 marks = SAMPLE_TEXTURE2D_LOD(_ContactTex, sampler_ContactTex, (sim - _FieldRect.xy) / _FieldRect.zw, 0);
                    [branch] if (marks.g * _PoolAmount > 0.02h)
                    {
                        [branch] if (_CMWaterLight.x > 0.5) { col = CMWlPool(col, sim, marks.g, i.positionWS.xz); dry = 1.0h - 0.70h * smoothstep(0.48h, 0.56h, marks.g); }
                        else col = CMPool(col, sim, marks.g, _Time.y);
                    }
                    lamp = marks.ba;   // light from braziers and crystals (0 unless water and light is on)
                    half contact = marks.r * _ContactAmount;
                    col *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.42h, 0.47h, 0.56h), contact);   // cooler as it darkens, never black
                }

                // Flat; cast shadows only.
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                half atten = MainLightRealtimeShadow(shadowCoord);
                half3 paint = col;
                half lit = atten < 0.5 ? 0.0h : 1.0h;
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS) && !defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                // Second polish: one hard cut through a coarse shadow map gives stairs. The mean of four reads around the point has a
                // smooth outline, and the edge is a few pixels wide. The reads are a fixed step apart on the ground, never one of the
                // map's own pixels: URP sets _MainLightShadowmapSize only where soft shadows are supported (none of our levels) and
                // leaves the size of its empty 1 x 1 map in it, a step of a whole map, which lost every shadow on the ground.
                [branch] if (_Polish2 > 0.5h)
                {
                    float3 p = i.positionWS, e = float3(0.050, 0.0, 0.020), f = float3(-0.020, 0.0, 0.050);   // u
                    half sum = MainLightRealtimeShadow(TransformWorldToShadowCoord(p + e)) + MainLightRealtimeShadow(TransformWorldToShadowCoord(p - e))
                             + MainLightRealtimeShadow(TransformWorldToShadowCoord(p + f)) + MainLightRealtimeShadow(TransformWorldToShadowCoord(p - f));
                    lit = smoothstep(0.32h, 0.68h, sum * 0.25h);
                }
            #endif
                col = lerp(lerp(col * 0.66, _ShadowTint.rgb, 0.12), col, lit);
                col = CMTodGrade(col, lit, 0.0h);
                [branch] if (_CMWaterLight.x > 0.5) col = CMWlGround(col, paint * dry, lit, i.air, lamp, i.positionWS.xz);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DVert
            #pragma fragment DFrag
            float4 DVert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half DFrag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex NVert
            #pragma fragment NFrag
            struct NA { float4 p : POSITION; };
            struct NV { float4 p : SV_POSITION; };
            NV NVert(NA i) { NV o; o.p = TransformObjectToHClip(i.p.xyz); return o; }
            half4 NFrag(NV i) : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
