// CM/Toon shared declarations (V-01, U-008: the one shared flat shader; art direction 2026-11-12 sections 2.2 and 2.3).
// Every pass of CMToon.shader includes this file so the UnityPerMaterial block is identical in all of them, which keeps
// the shader SRP Batcher compatible. Starting values live in the shader's Properties block; tuning goes through a U-###.
#ifndef CM_TOON_COMMON_INCLUDED
#define CM_TOON_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
// SRGBToLinear / LinearToSRGB for the vertex-colour mode.
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
// Time of day (arena night life 1): the global grade, the void colour, stars and moon; all globals 0 = Day.
#include "CMTimeOfDay.hlsl"
// The clean windows before a hidden body, the lens sphere, the line of sight (all zero = no effect).
#include "CMFadeVolumes.hlsl"

CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    half4 _TeamColor;
    half _MidMultiplier;
    half _ShadowMultiplier;
    half4 _ShadowTint;
    half _ShadowTintAmount;
    half _LitThreshold;
    half _ShadowThreshold;
    half _BandSoftness;
    half _TopBandLift;
    half4 _OutlineColor;
    float _OutlinePx;
    float _OutlineSource;
    half _RimWidth;
    half _RimStrength;
    float _ColorMode;
    half4 _TeamCloth;
    half4 _TeamGlow;
    half4 _TeamDark;
    half4 _DefaultCloth;
    half4 _DefaultGlow;
    half4 _DefaultDark;
    // Props v2 marker codes (3 marker light, 7 marker dark): team, self-lit, unlined.
    half4 _TeamMarker;
    half4 _TeamMarkerDark;
    half4 _DefaultMarker;
    half4 _DefaultMarkerDark;
    // World art (2026-11-12): band multipliers per channel (foliage bands), lit multiplier (crystals), whether a cast
    // shadow drops the band, height fog below the islands, constant-pixel extrusion along UV2 (waterfall foam).
    half _LitMultiplier;
    half4 _MidRatio;
    half4 _ShadowRatio;
    half _ReceiveShadows;
    half4 _FogColor;
    float _FogTop;
    float _FogBottom;
    half _FogAmount;
    float _ExtrudePx;
    // Art refresh 2 (2026-11-12): painted face decal over vertex colour (UV0, mixed by its alpha before the bands), the
    // Kaiju berserk darkening of fixed colours, and a per-vertex outline weight in UV4.x (0 = no hull: faces).
    float _DecalOn;
    float _Berserk;
    half4 _BerserkMul;
    half4 _BerserkTint;
    half _BerserkTintAmount;
    float _OutlineWeightUV4;
    // World reactions (2026-11-12, physics audit seat "world reactions"): _SwayOn reads UV5 (pivot xz, weight, kind) and
    // displaces the vertex in every pass; _WaterFlow scrolls the water stripes and draws ripple rings; _WobbleUV4Y reads
    // a hair / scarf / tabard wobble weight from UV4.y (art supplies it; 0 everywhere = no motion). All default 0.
    float _SwayOn;
    float _WaterFlow;
    float _WobbleUV4Y;
    // Sharpness switch "normals" (batch 12 AB): 0 the imported normals, 1 the by-position smoothed ones in UV3
    // (Editor/Art/SharpNormalsPostprocessor; characters only, ArtMaterials sets it). Default 0: no other mesh reads UV3 here.
    float _SmoothNormals;
    // b14 polish (Kaiju readability at night): a type hue as a soft fresnel emissive plus a per-type pattern on the body
    // (KaijuAnimator sets both through its one property block; 0 on every other material, so nothing else changes).
    half4 _KaijuGlow;
    float _KaijuPattern;
    // b15 view polish r2 (Kaiju identity): the Kaiju's tone (rgb a linear tint, a a saturation multiplier about the luma).
    // a above 0 marks a Kaiju (KaijuAnimator sets it hatched or not; 0 on every other material, so nothing else changes):
    // its body skips the character band fill and gain and takes half the time-of-day grade (CM_KAIJU_TOD_SHARE).
    half4 _KaijuTone;
    // b14 polish (team read from above): share of the team cloth laid over top-facing fixed (code 0) colours.
    half _TeamTopTint;
    // px impact pop (fix round 5): the hit flash. rgb the flash colour, a the share (0 off on every material but the
    // CombatFx flash copies). Applied UNSHADED after the bands, time of day, rim and base map in the main pass, so the
    // whole body reads as one flat bright silhouette on the impact frame whatever its texture or the light.
    half4 _HitFlash;
    // World finish, step 3: how strongly the paint grain (_CMGrainTex) shows on this material. 0 on every material but the
    // scenery's own copies (WorldFinish.AddGrain), so characters never read the sheet.
    half _GrainAmount;
    // The blue crystals of a base map in red: 1 on the red Miner only (ArtMaterials.ForTeam).
    half _CrystalRed;
    // 1 on what a fighter carries in his arms and on his back: his gear, so no window is opened in it (CMToonIsBody).
    half _CarriedGear;
    // Stone between the third-person lens and a body (StoneGhost.cs). 0 everywhere else; 1 a scenery group's own material while a strip
    // is open in it (without the strip), 2 the strip itself, blended, 3 both in one (a wall piece of several materials). The others are render states (blend, cull, and the outline pass's cull and mask).
    half _Ghost;
    half _GhostSrc;
    half _GhostDst;
    half _GhostCull;
    half _HullCull;
    half _HullMask;
    // World finish, step 6 (CMFinish.hlsl): x worn edges, y cliff, z 1 water 2 clouds, w line in its own colour. 0 = as before.
    half4 _Finish;
    // World polish 1: a fighter's lines (ArtMaterials.ForTeam). rgb the dark line inside the body, a 1 = on; _OutlineColor is then
    // the outer line only. _LineBody: x the feet and y the middle over the model's root (u), z how far the outer line is laid behind
    // the body (u), w how much wider it is (px at 1080p).
    half4 _LineInside;
    float4 _LineBody;
    // PlayerOnTop.cs: the player's own fighter is laid this much nearer to the lens (u; CMOwnNear.hlsl). 0 = where he is.
    float _OwnNear;
    // ClearKnot.cs: the team's share on packs and broad backs (_BackMap says where). 0 = none.
    half _BackTint;
    // The grown kaiju (KaijuLook.cs): x 1 = its painted body, y corruption 0..1; the glow of its crystals (a 1 = recolour them), the
    // colour of their brightest facets (a 1 = on), a tint of stone and hide (a = saturation). All in sRGB numbers. 0 = every other model.
    half4 _KaijuLook;
    half4 _KaijuLookGlow;
    half4 _KaijuLookLight;
    half4 _KaijuLookTone;
    half _NoMask;   // the picture has no alpha (the young kaiju): nothing in it is team cloth or light
CBUFFER_END

// World finish: the grain sheet, one for the whole world (global, WorldFinish.AddGrain).
TEXTURE2D(_CMGrainTex);
SAMPLER(sampler_CMGrainTex);
float4 _CMHillFloor;   // the hill's stone floor: x, z, reach squared, share of the grain its flat faces keep (never set: no effect)
#include "CMOwnNear.hlsl"
#include "CMGrain.hlsl"
#include "CMFinish.hlsl"
#include "CMCorrupt.hlsl"
TEXTURE2D(_CMWearTex);   // what the match has left on the ground (GroundPaint.cs)
SAMPLER(sampler_CMWearTex);
#include "CMBattleMarks.hlsl"
#include "CMDugBridge.hlsl"   // the bridge squares that are dug out

// Outside the per-material block (textures are not CBUFFER members; SRP Batcher compatible).
TEXTURE2D(_FaceTex);
SAMPLER(sampler_FaceTex);

// World reactions globals (contract C1 of the physics build list; set by Runtime/View/World/ForceField.cs). Every one is
// 0 until it runs, which means no motion at all. PR #30's _CMFxImpulses / _CMFxImpulseCount are retired.
// _CMForceTex: RGBA half over a square window following the camera target: RG push (world x, z), B pressure (walkers,
// bridge sag, water rings). _CMForceTexWindow: world origin x, world origin z, window size (u), unused.
// _CMForces[16 x 2]: the 16 live force slots, (pos x, pos z (world), radius, strength x remaining life) and
// (dir x, dir z, age s, shape); _CMForceCount slots used. _CMWind: world dir x, dir z, strength 0..1, gust frequency
// (Hz). _CMSwayParams: x amplitude (0 off, 1 full, 0.25 reduced motion), y bridge sag (u at full pressure), z 1 when
// _CMForceTex is bound (Medium, High; Low reads the 16 slots instead), w view time (s).
TEXTURE2D(_CMForceTex);
SAMPLER(sampler_CMForceTex);
float4 _CMForceTexWindow;
float4 _CMForces[32];
float _CMForceCount;
float4 _CMWind;
float4 _CMSwayParams;
// World finish, step 7 (life): _CMLife 1 on / 0 off (WorldFinish.ApplyLife at every world build). _CMFeet: the fighters nearest the
// camera, (world x, z, reach, strength), for the grass on Low, which has no force texture (ForceField.PickFeet).
float _CMLife;
float4 _CMFeet[8];
float _CMFeetCount;
// A bridge gives under those on it (Runtime/View/BridgeGive.cs). _CMGive: x loads in use, y 1 on, z the most it gives (u). Each load: A its
// place (world x, z) and the way its bridge runs, B its depth, half its level part, 1 / its reach, how far to the side it counts.
float4 _CMGive;
float4 _CMGiveA[44];
float4 _CMGiveB[44];
float4 _CMWaterLight;   // WaterLight.cs (CMWaterLight.hlsl says what is in it): x 1 on, 0 off

// A fighter, his gear or the kaiju: never opened by a window, so nobody has holes in him (they carry the rigged outline or a rim light).
float CMToonIsBody()
{
    return abs(_OutlineSource - 3.0) < 0.5 || _RimStrength > 0.0h || _KaijuTone.a > 0.0h || _KaijuLook.x > 0.5h || _CarriedGear > 0.5h ? 1.0 : 0.0;
}

// Everything that takes pixels away, in every pass alike (the depth passes must leave the same holes): a dug bridge square, the
// round windows before a hidden body, the low views' line of sight (CMFadeVolumes.hlsl). Gives back how far outside a window's edge
// the point is (u, at most 1); behind is above 0 for the outline only.
float CMToonFade(float3 positionWS, float behind, float owner)
{
    // Scenery only: never a body, never the torn or mended boards. Those wear the paint grain too (WorldView.SkirtMaterial), so the grain
    // alone does not tell them from a deck: they are the only ones of these with outline weights in UV4 (TerrainEditMesh.Material).
    if ((_SwayOn > 0.5 || _GrainAmount > 0.0h) && _OutlineWeightUV4 < 0.5) CMDugBridgeClip(positionWS);
    float body = CMToonIsBody();
    float edge = CMFadeWindows(positionWS, body, behind, owner);
    clip(edge);
    if (body < 0.5 && !CMFadeInSelf(positionWS) && CMFadeLine(positionWS)) discard;
    return edge;
}

// Not drawn by this material: 1 draws what lies outside the strip, 2 what lies inside. Ask CMToonGhost first. Most of a strip near the lens is
// stone behind stone that is all thrown away, so the lit pass asks before it works out any light.
bool CMToonGhostCut(half share)
{
    if (_Ghost < 0.5h || _Ghost > 2.5h) return false;
    return _Ghost < 1.5h ? share >= (_CMGhostPlain > 0.0 ? (half)_CMGhostPlain : 0.004h) : share < 0.004h;
}

// The grown kaiju between the lens and the fighter (GrownWindow.cs, the same sums): x = what is left of it here, y = the dark line round its window.
half2 CMGrown(float3 positionWS)
{
    float3 to = _CMGhostWindow.xyz - _WorldSpaceCameraPos, d = positionWS - _WorldSpaceCameraPos;
    float t = dot(d, to) / max(dot(to, to), 1e-4), r = _CMGhostWindow.w, open = 0.0, ring = 0.0;
    if (r > 0.02 && t > 0.0)
    {
        float off = length(d - to * t) / max(t, 1e-3), before = saturate((1.0 - t) * length(to) / 0.3);   // only what is nearer than he is
        open = before * (1.0 - smoothstep(0.86 * r, 0.94 * r, off));
        ring = before * smoothstep(0.84 * r, 0.90 * r, off) * (1.0 - smoothstep(0.95 * r, 1.0 * r, off));
    }
    return half2(lerp(1.0 - _CMGhostBody.y, _CMGhostBody.z, open) * smoothstep(0.35, 1.0, length(d)), ring);
}

// See-through stone is drawn once: by the group's own material outside the strip, by the see-through one inside. share: how see-through it
// is here; what comes back is its opacity.
half CMToonGhost(float3 positionWS, float owner, out half share)
{
    share = 0.0h;
    if (_Ghost < 0.5h) return 1.0h;
    if (_Ghost > 5.5h && _Ghost < 6.5h)   // the grown kaiju stays, but for a window
    {
        half left = CMGrown(positionWS).x;
        share = 1.0h - left;
        return left;
    }
    if (_Ghost > 4.5h)   // the young kaiju (5) or a plant, a crystal, a prop (7): as a whole, and nothing of it right at the lens
    {
        share = _Ghost > 6.5h ? (half)CMGoneShare(owner) : (half)_CMGhostBody.x;
        return 1.0h - share * (1.0h - 0.2h * (half)smoothstep(1.5, 4.0, length(positionWS - _WorldSpaceCameraPos)));
    }
    if (_Ghost > 3.5h)   // the egg, all of it alike; what shines on it keeps more (CMToon.shader)
    {
        share = (half)_CMGhostEgg.z;
        return 1.0h - share * (1.0h - 0.12h * (half)smoothstep(1.0, 2.5, length(positionWS - _WorldSpaceCameraPos)));
    }
    share = owner > 1.5 ? 0.0h : (half)CMGhostShare(positionWS);   // a piece with a number goes as a whole or not at all
    return _Ghost < 1.5h ? 1.0h : 1.0h - share * (1.0h - (half)CMGhostLeft(positionWS));
}

void CMToonFadeClip(float3 positionWS, float4 positionCS, float owner)
{
    CMToonFade(positionWS, 0.0, owner);
    half share;
    CMToonGhost(positionWS, owner, share);
    if (CMToonGhostCut(share)) discard;
}

// Shared vertex input. uv0 is read only when _DecalOn is set and outlineW (UV4.x, baked by ArtImportPostprocessor) only
// when _OutlineWeightUV4 is set, for the same reason as UV3 below: meshes without the channel are never asked for it.
// Shared vertex input. color.r is the team mask (vertex colour layer "TeamMask", U-043):
// 1 paints _TeamColor, 0 keeps _BaseColor, values between lerp.
// texcoord3.xyz is a smoothed outline direction (object space), read only when _OutlineSource is 2: a mesh without UV3
// does not get zeros on every graphics API (Metal fed the capsule primitive another channel and broke its line).
// Named CMToonAttributes because URP's ShadowCasterPass.hlsl declares its own "Attributes".
struct CMToonAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    half4  color      : COLOR;
    float2 uv0        : TEXCOORD0;
    float3 extrudeOS  : TEXCOORD2;
    float4 outlineOS  : TEXCOORD3;   // w: whose the vertex is (FadeOwner.cs); a mesh of three numbers reads 1 = nobody's
    float2 outlineW   : TEXCOORD4;
    float4 sway       : TEXCOORD5;
};

// Sharpness switch "normals" (batch 12 AB): the lighting normal of a vertex. With _SmoothNormals 0 exactly the imported
// normal. Else UV3 (the outlineOS slot; characters draw their hull from TANGENT, _OutlineSource 3, so UV3 is free on them)
// holds the 60 degree by-position smoothed normal in the vertex's own frame: x along the tangent made orthogonal to N,
// y along N x T, z along N. UV3 is not skinned but N and T are, so the frame rebuilt here turns with the bones
// (SharpNormalsPostprocessor.DecodeInFrame is the C# twin). T nearly parallel to N: the imported normal.
float3 CMToonSmoothNormalOS(CMToonAttributes input)
{
    if (_SmoothNormals <= 0.0) return input.normalOS;
    float3 n = normalize(input.normalOS);
    float3 t = input.tangentOS.xyz - n * dot(n, input.tangentOS.xyz);
    float tl = length(t);
    if (tl < 0.05) return input.normalOS;
    t /= tl;
    float3 e = input.outlineOS.xyz;
    float3 s = e.x * t + e.y * cross(n, t) + e.z * n;
    return normalize(lerp(n, s, _SmoothNormals));
}

// Vertex-colour mode (_ColorMode 1; Blender art import 2026-11-12). The art's colour set "Col" carries the lit colour
// in RGB (sRGB hex from the bible) and a mask code in A, read here in eighths:
//   0 fixed (banded)        1 fixed glow, lined (self-lit)   2 fixed glow (self-lit, no hull; alpha 0.25: the Farmer's
//                                                            biomass glow, never team-swapped)
//   4 team dark (banded)    5 team glow, lined (self-lit)    6 team glow (self-lit, no hull)    8 team cloth (banded)
//   3 team marker light (self-lit, no hull)    7 team marker dark (self-lit, no hull)   (props v2, 2026-11-12: Azure
//   authored #27F8F8 / #43C2C5, Crimson #E6A595 / #D6594F)
// Team channels are authored in one allegiance (the _Default* colours) and swapped by the team-glow contract of the
// Kaiju v1 art: out = target * max(rgb) / max(default), in sRGB as the art authored it, so the baked facet brightness
// survives the hue change and an authored-colour pixel becomes exactly the target colour.
int CMToonMaskCode(half a)
{
    return (int)round(a * 8.0h);
}

half3 CMToonSwap(half3 rgbSrgb, half3 targetLinear, half3 authoredLinear)
{
    half3 target = LinearToSRGB(targetLinear);
    half3 authored = LinearToSRGB(authoredLinear);
    half k = max(rgbSrgb.r, max(rgbSrgb.g, rgbSrgb.b)) / max(1e-4h, max(authored.r, max(authored.g, authored.b)));
    return saturate(target * k);
}

// Albedo (linear) and self-lit flag of one vertex colour.
void CMToonVertexColour(half4 col, out half3 albedo, out half selfLit)
{
    int code = CMToonMaskCode(col.a);
    half3 rgb = col.rgb;
    if (code == 4) rgb = CMToonSwap(rgb, _TeamDark.rgb, _DefaultDark.rgb);
    else if (code == 5 || code == 6) rgb = CMToonSwap(rgb, _TeamGlow.rgb, _DefaultGlow.rgb);
    else if (code == 8) rgb = CMToonSwap(rgb, _TeamCloth.rgb, _DefaultCloth.rgb);
    else if (code == 3) rgb = CMToonSwap(rgb, _TeamMarker.rgb, _DefaultMarker.rgb);
    else if (code == 7) rgb = CMToonSwap(rgb, _TeamMarkerDark.rgb, _DefaultMarkerDark.rgb);
    // Kaiju berserk (kaiju v3 report, kaiju_palette.py): fixed colours only, in sRGB, before the bands:
    // fixed' = lerp(fixed, lerp(fixed * (0.82, 0.56, 0.78), Corruption #8E3FD1, 0.15), _Berserk).
    if (code == 0 && _Berserk > 0.0)
        rgb = lerp(rgb, lerp(rgb * _BerserkMul.rgb, LinearToSRGB(_BerserkTint.rgb), _BerserkTintAmount), _Berserk);
    selfLit = (code == 1 || code == 2 || code == 3 || code == 5 || code == 6 || code == 7) ? 1.0h : 0.0h;
#if defined(UNITY_COLORSPACE_GAMMA)
    albedo = rgb;
#else
    albedo = SRGBToLinear(rgb);
#endif
}

// 0 where the vertex colour mode marks an unlined glow or marker (codes 2, 3, 6 and 7), else 1: the hull collapses
// there. Codes 1 and 5 are lined glows (the bible inks them) and keep the hull.
half CMToonOutlineMask(half4 col)
{
    if (_ColorMode < 0.5) return 1.0h;
    int code = CMToonMaskCode(col.a);
    return (code == 2 || code == 3 || code == 6 || code == 7) ? 0.0h : 1.0h;
}

// The painted face decal (Kaiju_Face.png, Warrior_Face.png, MinerFace.png) over the linear albedo, by its alpha; faces
// that show no face map to a transparent texel. Banded afterwards like the vertex colour it covers.
half3 CMToonDecal(half3 albedo, float2 uv)
{
    if (_DecalOn < 0.5) return albedo;
    half4 d = SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, uv);
    return lerp(albedo, d.rgb, d.a);
}

// Textured Warrior pilot (batch 12 AB, part B): keyword _CMTOON_BASEMAP, enabled only on the materials of a model with a
// base map (ArtMaterials), so every untextured model compiles and draws exactly as before. _BaseMap: sRGB rgb = the lit
// colour (baked from the generator's original 4K texture), alpha = the team mask: 0 fixed, 0.5 team cloth (banded),
// 1 team glow (self-lit); in between (bilinear, mips, compression) lerps. Team channels swap as the vertex-colour codes
// do (CMToonSwap, in sRGB). Replaces the vertex-colour albedo; the bands, rim, time of day and fog that follow are shared.
TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

// A bright blue of the paint itself (sRGB) in red. Each facet keeps its brightness and its paleness; navy cloth, stone and lamps are
// not touched. The Miner has one picture with blue crystals in it, so on the red team they were the other team's colour.
half3 CMToonCrystalRed(half3 srgb)
{
    if (srgb.b < srgb.r + 0.18h || srgb.b < srgb.g * 0.98h || srgb.b < 0.5h) return srgb;
    return half3(srgb.b, lerp(srgb.r, srgb.g, 0.15h), lerp(srgb.r, srgb.g, 0.19h));
}

void CMToonBaseMapColour(float2 uv, out half3 albedo, out half selfLit)
{
    half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
#if defined(UNITY_COLORSPACE_GAMMA)
    half3 srgb = t.rgb;
#else
    half3 srgb = LinearToSRGB(t.rgb);
#endif
    if (_NoMask > 0.5h) t.a = 0.0h;
    half cloth = saturate(t.a * 2.0h);
    half glow = saturate(t.a * 2.0h - 1.0h);
    half3 c = lerp(srgb, CMToonSwap(srgb, _TeamCloth.rgb, _DefaultCloth.rgb), cloth);
    c = lerp(c, CMToonSwap(srgb, _TeamGlow.rgb, _DefaultGlow.rgb), glow);
    if (_CrystalRed > 0.5h && cloth < 0.4h) c = CMToonCrystalRed(srgb);
    selfLit = glow > 0.5h ? 1.0h : 0.0h;
#if defined(UNITY_COLORSPACE_GAMMA)
    albedo = c;
#else
    albedo = SRGBToLinear(c);
#endif
}

// The grown kaiju's painted body. _BaseMap: rgb the colour, a = crystals, seams and eyes. _KaijuGlowMap: rgb its light, a = stone and
// hide. _KaijuCorruptMap (plain numbers): r when a place turns, g how purple, b how dark. First the look (KaijuLook.cs), then the
// corruption over it; the artist's own sums, on sRGB values. emitLinear is added after the light bands, so it shines at night.
TEXTURE2D(_KaijuGlowMap);
SAMPLER(sampler_KaijuGlowMap);
TEXTURE2D(_KaijuCorruptMap);
SAMPLER(sampler_KaijuCorruptMap);

// How much of a painted colour (sRGB numbers) is crystal cyan; the lime crown, moss and eyes are not.
half CMToonKaijuCyan(half3 c)
{
    return smoothstep(0.55h, 0.75h, c.b / max(c.g, 1e-3h));
}

// How much of it is the egg's lime: its seams and the light in them. Its picture has no mask; the stones of the shell are not lime.
half CMToonKaijuLime(half3 c)
{
    return (1.0h - smoothstep(0.28h, 0.50h, c.b / max(c.g, 1e-3h))) * smoothstep(0.30h, 0.50h, c.g);
}

// A crystal of brightness l (sRGB grey) in the look's own colours.
half3 CMToonKaijuCrystal(half l)
{
    half3 glow = _KaijuLookGlow.rgb;
    if (_KaijuLookLight.a > 0.5h)
    {
        half q = 0.8h * saturate((l - 0.64h) / 0.16h);
        return glow * (0.35h + 0.65h * min(l / 0.62h, 1.0h)) * (1.0h - q) + _KaijuLookLight.rgb * q;
    }
    half t = l / 0.80h;
    return t < 1.0h ? glow * (0.35h + 0.65h * t) : lerp(glow, half3(1.0h, 1.0h, 1.0h), 0.8h * saturate((t - 1.0h) / 0.40h));
}

// The young ones' crystals: one picture, no mask in it (the vertex colour says where the crystals are).
half3 CMToonKaijuCrystals(half3 albedo)
{
#if defined(UNITY_COLORSPACE_GAMMA)
    half3 c = albedo;
#else
    half3 c = LinearToSRGB(albedo);
#endif
    half k = CMToonKaijuCyan(c);
    if (_KaijuLookGlow.a > 1.5h) k = max(k, CMToonKaijuLime(c));   // while it grows up (GrowingUp) the lime ones turn too
    c = lerp(c, CMToonKaijuCrystal(dot(c, half3(0.3h, 0.59h, 0.11h))), k);
#if defined(UNITY_COLORSPACE_GAMMA)
    return c;
#else
    return SRGBToLinear(c);
#endif
}

// The same purple as the grown one's corruption (#8F3DF2), as bright as the painted colour was: dark pupils stay dark.
half3 CMToonKaijuFear(half3 albedo)
{
#if defined(UNITY_COLORSPACE_GAMMA)
    half3 c = albedo;
#else
    half3 c = LinearToSRGB(albedo);
#endif
    half l = saturate(dot(c, half3(0.3h, 0.59h, 0.11h)));
    half3 purple = saturate(half3(0.561h, 0.239h, 0.949h) * (0.35h + 1.0h * l));
    purple = lerp(purple, half3(0.93h, 0.86h, 1.0h), 0.8h * smoothstep(0.88h, 1.0h, l));   // the glint in an eye, the lightest edge of a crystal
    c = lerp(c, purple, saturate(_KaijuLook.y) * smoothstep(0.10h, 0.25h, l));
#if defined(UNITY_COLORSPACE_GAMMA)
    return c;
#else
    return SRGBToLinear(c);
#endif
}

// The grown kaiju fills half the screen in third person: a texel of his skin is then several pixels wide. _KaijuCorruptMap.a is a soft height over the
// moss (0.5 = its edge), so the edge itself is worked out here, one pixel wide, and what lies beside it is read a texel and a half away from it.
// Only where a texel is wider than a pixel: from above nothing of this happens. Every other map has an even alpha there, and no edge.
// Texels of his skin that one pixel crosses. Asked of the picture on the graphics card: Very Low and Low load only its half-size step
// (the mip limit group KaijuClose), and its _TexelSize is not promised to know that.
float CMToonKaijuTexels(float2 dx, float2 dy)
{
    uint side, height;
    _BaseMap.GetDimensions(side, height);
    return side * sqrt(max(dot(dx, dx), dot(dy, dy)));
}

void CMToonKaijuMoss(float2 uv, float2 dx, float2 dy, float texels, float moss, half close, inout half4 b, inout half4 e)
{
    float2 g = float2(ddx(moss), ddy(moss));
    float slope = length(g);
    if (close > 0.0h && slope > 1e-5)
    {
        float off = (moss - 0.5) / slope;   // pixels to the edge, above 0 on the moss
        float beside = min(1.5 / max(texels, 1e-4), 24.0);
        if (abs(off) < beside)
        {
            float2 pixel = (dx * g.x + dy * g.y) / slope, on = uv + pixel * (beside - off), out_ = uv - pixel * (beside + off);
            half k = saturate(off + 0.5);
            b = lerp(b, lerp(SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, out_, dx, dy), SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, on, dx, dy), k), close);
            e = lerp(e, lerp(SAMPLE_TEXTURE2D_GRAD(_KaijuGlowMap, sampler_KaijuGlowMap, out_, dx, dy), SAMPLE_TEXTURE2D_GRAD(_KaijuGlowMap, sampler_KaijuGlowMap, on, dx, dy), k), close);
        }
    }
}

void CMToonKaijuLook(float2 uv, out half3 albedo, out half3 emitLinear)
{
    half4 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
    half4 e = SAMPLE_TEXTURE2D(_KaijuGlowMap, sampler_KaijuGlowMap, uv);
    float4 map = SAMPLE_TEXTURE2D(_KaijuCorruptMap, sampler_KaijuCorruptMap, uv);
    float2 dx = ddx(uv), dy = ddy(uv);
    float texels = CMToonKaijuTexels(dx, dy);
    half close = saturate(2.0 - 2.0 * texels);
    CMToonKaijuMoss(uv, dx, dy, texels, map.a, close, b, e);
#if !defined(UNITY_COLORSPACE_GAMMA)
    b.rgb = LinearToSRGB(b.rgb);
    e.rgb = LinearToSRGB(e.rgb);
#endif
    const half3 grey = half3(0.3h, 0.59h, 0.11h);
    half l = dot(b.rgb, grey);
    half3 body = clamp((l + (b.rgb - l) * _KaijuLookTone.a) * _KaijuLookTone.rgb, 0.0h, 0.92h);
    half3 c = lerp(b.rgb, body, e.a);
    half3 emit = e.rgb;
    if (_KaijuLookGlow.a > 0.5h)
    {
        half cyan = b.a * CMToonKaijuCyan(b.rgb);   // crystals and seams; the lime crown and eyes stay
        if (_KaijuLookGlow.a > 1.5h) cyan = max(cyan, CMToonKaijuLime(b.rgb));   // the egg (PaintedEgg.Tint): its lime seams too
        half3 glow = _KaijuLookGlow.rgb;
        half3 was = c, lit = lerp(emit, 0.7h * pow(max(glow, 1e-3h), 1.5h) * saturate(dot(emit, grey) / 0.62h), cyan);
        c = lerp(was, CMToonKaijuCrystal(l), cyan);
        emit = lit;
        if (_KaijuLookGlow.a < 1.5h && cyan > 0.02h)
        {
            // Close by, the rim of a seam is a mix of stone and the painted cyan, and half of that cyan stood as a teal fringe beside the red light: take it out first.
            half s = max(min(cyan, 0.3h), smoothstep(0.3h, 0.7h, cyan));
            half3 stone = saturate((was - cyan * half3(0.208h, 0.812h, 0.878h)) / max(1.0h - cyan, 0.3h));
            half light = saturate((l - (1.0h - cyan) * dot(stone, grey)) / cyan);
            c = lerp(c, lerp(stone, CMToonKaijuCrystal(light), s), close);
            if (cyan > 0.05h) emit = lerp(lit, lit * min(s / cyan, 1.6h), close);
        }
    }
    if (_KaijuLook.y > 0.0h)
    {
        half on = smoothstep(0.0h, 1.0h, saturate((map.r - (1.0h - _KaijuLook.y * 1.12h)) / 0.12h));
        half v = on * map.g, d = on * map.b;
        half lum = 0.55h + 0.75h * saturate(dot(c, grey));
        c = lerp(c * lerp(half3(1.0h, 1.0h, 1.0h), half3(0.46h, 0.34h, 0.62h), d), saturate(half3(0.561h, 0.239h, 0.949h) * lum), v);   // #8F3DF2
        emit = emit * (1.0h - on) + half3(0.518h, 0.149h, 1.0h) * (v * 0.85h) + emit * (on * (1.0h - map.g) * 0.15h);                        // #8426FF
    }
#if defined(UNITY_COLORSPACE_GAMMA)
    albedo = c;
    emitLinear = emit;
#else
    albedo = SRGBToLinear(c);
    emitLinear = SRGBToLinear(saturate(emit));
#endif
}

// Pushes a clip-space position px pixels (at 1080p, scaled with the target height) along the screen projection of an
// object-space direction: the same constant-pixel rule as the hull, used for the waterfall foam band.
float4 CMToonPushPx(float4 positionCS, float3 dirOS, float px)
{
    float3 dirWS = TransformObjectToWorldDir(dirOS, true);
    float2 dirCS = mul((float3x3)GetWorldToHClipMatrix(), dirWS).xy;
    float len = length(dirCS);
    if (len > 1e-6)
    {
        float2 offset = dirCS / len * (px * 2.0 / 1080.0);
        offset.x *= _ScreenParams.y / _ScreenParams.x;
        positionCS.xy += offset * positionCS.w;
    }
    return positionCS;
}

// ------------------------------------------------------------------------------------------- world reactions
// UV of a world xz in the force window. The window texture is written with raw clip positions (ForceField's stamp mesh),
// so on platforms whose texture rows start at the top the logical v flips, exactly as the core Blit full-screen
// triangle does (GetFullScreenTriangleTexCoord).
float2 CMForceUV(float2 xz)
{
    float2 uv = (xz - _CMForceTexWindow.xy) / max(_CMForceTexWindow.z, 1e-3);
#if UNITY_UV_STARTS_AT_TOP
    uv.y = 1.0 - uv.y;
#endif
    return uv;
}

// Push (xy, world x / z) and pressure (z) at a world xz: the force texture at Medium and High, else the 16 force
// slots (Low). Fades to 0 over the outer 10% of the window so nothing pops as it scrolls.
float3 CMForceAt(float2 xz)
{
    float3 f = float3(0.0, 0.0, 0.0);
    if (_CMSwayParams.z > 0.5)
    {
        float2 uv = CMForceUV(xz);
        float edge = saturate(min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y)) * 10.0);
        if (edge > 0.0)
            f = SAMPLE_TEXTURE2D_LOD(_CMForceTex, sampler_CMForceTex, uv, 0).xyz * edge;
    }
    else
    {
        // Low tier: the 16 force slots directly (an expanding push front for radial shapes would need the texture).
        [unroll] for (int i = 0; i < 16; i++)
        {
            float4 a = _CMForces[i * 2];
            float2 d = xz - a.xy;
            float dist = length(d);
            float k = saturate(1.0 - dist / max(a.z, 1e-3)) * a.w * step((float)i, _CMForceCount - 0.5);
            f.xy += d / max(dist, 1e-3) * k;
            f.z += k;
        }
    }
    return f;
}

float CMToonHash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

// How hard all loads press a deck here (u), before the place's own weight. BridgeGive.Press is its twin: the feet stand on this very number.
float CMBridgeGive(float2 xz)
{
    float sum = 0.0;
    [loop] for (int i = 0; i < (int)_CMGive.x; i++)
    {
        float4 a = _CMGiveA[i], b = _CMGiveB[i];
        float2 d = xz - a.xy;
        float q = saturate((abs(dot(d, a.zw)) - b.y) * b.z);
        float k = 1.0 - q * q;
        sum += b.x * k * k * step(abs(d.x * a.w - d.y * a.z), b.w);
    }
    return sum * _CMGive.z / (abs(sum) + _CMGive.z);
}

// The ONE sway function (world space offset). sway = UV5 baked by WorldView.MakeGroup: pivot x, pivot z (world), weight
// (0 at the root, 1 at the free tip: height squared for foliage, sin along the span for bridge decks), kind:
// 1 grass / flowers, 2 bush, 3 tree, 4 banner, 5 bridge deck, 6 lantern (pendulum), 7 water (no vertex motion),
// 8 hung cloth (world finish 7: only the cloth of a banner that carries its own frame; the weight grows down from the rod).
// Wind (2-octave sine, per-piece phase from the pivot hash) plus the force field read at the pivot (a whole tuft bends
// together; bridge decks read it at the vertex so the deck dips under the walker). Clamped to 0.6 u (bounds grow 0.6).
float3 CMToonSwayOffset(float3 positionWS, float4 sway)
{
    float w = sway.z;
    float amp = _CMSwayParams.x;
    if (w <= 0.0) return float3(0.0, 0.0, 0.0);
    int kind = (int)round(sway.w);
    float give = 0.0;
    [branch] if (kind == 5 && _CMGive.x > 0.5) give = CMBridgeGive(positionWS.xz) * w;   // in full with reduced motion too: the feet are there
    if (amp <= 0.0) return float3(0.0, -give, 0.0);
    if (kind <= 0 || kind == 7) return float3(0.0, 0.0, 0.0);
    float2 pivot = sway.xy;
    float t = _CMSwayParams.w;
    float phase = CMToonHash12(pivot);
    float windAmp = kind == 1 ? 0.10 : (kind == 2 ? 0.05 : (kind == 3 ? 0.06 : (kind == 4 ? 0.16 : (kind == 6 ? 0.05 : 0.0))));
    float pushAmp = kind == 1 ? 0.45 : (kind == 2 ? 0.22 : (kind == 3 ? 0.10 : (kind == 4 ? 0.30 : (kind == 6 ? 0.25 : 0.0))));
    if (kind == 8) { windAmp = 0.14; pushAmp = 0.22; }
    // World finish 7: enough to be seen from the match camera; trees and bushes lean with the same gusts as the grass. Low (no force map) keeps it small.
    windAmp *= 1.0 + _CMLife * (kind == 3 ? (_CMSwayParams.z > 0.5 ? 2.4 : 0.0) : (kind == 2 ? (_CMSwayParams.z > 0.5 ? 1.4 : 0.0) : (kind == 1 ? 0.6 : 0.0)));
    float slow = kind == 4 ? 5.3 : 1.7;
    float fast = kind == 4 ? 9.1 : 3.9;
    float gust = 0.55 + 0.45 * sin(t * 6.2831853 * _CMWind.w + dot(pivot, float2(0.11, 0.07)));
    float wave = 0.65 * sin(t * slow + phase * 6.2831853) + 0.35 * sin(t * fast + phase * 11.0);
    float2 off = _CMWind.xy * (_CMWind.z * gust * (0.6 + 0.4 * wave)) * windAmp;
    float3 f = CMForceAt(kind == 5 ? positionWS.xz : pivot);
    [branch] if (kind == 1 && _CMLife > 0.5 && _CMSwayParams.z < 0.5)   // Low: grass parts round the nearest fighters' feet
    {
        [unroll] for (int k = 0; k < 8; k++)
        {
            float2 d = pivot - _CMFeet[k].xy;
            float r = length(d);
            float push = saturate(1.0 - r / max(_CMFeet[k].z, 1e-3)) * _CMFeet[k].w * step((float)k, _CMFeetCount - 0.5);
            f.xy += d / max(r, 1e-3) * push;
            f.z += push * 0.5;
        }
    }
    off += f.xy * pushAmp;
    if (kind == 3 || kind == 6)
    {
        // Tree shake / lantern swing: an oscillation whose size follows the local push.
        float m = saturate(length(f.xy));
        float fl = length(f.xy);
        float2 axis = fl > 1e-3 ? f.xy / max(fl, 1e-3) : float2(0.7071, 0.7071);
        off += axis * (m * sin(t * (kind == 3 ? 21.0 : 7.0) + phase * 6.2831853) * (kind == 3 ? 0.06 : 0.12));
    }
    if (_CMLife > 0.5)
    {
        // Leaves tremble a little on their own; cloth carries a wave that runs down and out along it.
        if (kind == 2 || kind == 3) off += float2(sin(t * 2.6 + dot(positionWS, float3(3.1, 2.3, 1.9))), sin(t * 3.3 + dot(positionWS, float3(1.7, 2.9, 3.7)))) * 0.022;
        if (kind == 4 || kind == 8) off += _CMWind.xy * (0.05 * sin(t * 5.6 + positionWS.y * 5.0 - dot(positionWS.xz, _CMWind.xy) * 4.0));
    }
    off *= w * amp;
    float len = length(off);
    if (len > 0.6) { off *= 0.6 / len; len = 0.6; }
    float3 o = float3(off.x, -0.5 * len * len, off.y);
    // The clumps of a crown ride up and down, each on its own beat (its pivot is its own middle); not on Low.
    if ((kind == 2 || kind == 3) && _CMLife > 0.5 && _CMSwayParams.z > 0.5) o.y += sin(t * 1.9 + phase * 6.2831853) * 0.035 * w * amp;
    if (kind == 1) o.y -= saturate(f.z) * 0.12 * w * amp;                         // flattened under a blast or a walker
    if (kind == 5)
    {
        // Water and light on Low, which has no force map: a deck gives under the nearest feet and the kaiju (z their reach, w their push).
        [branch] if (_CMWaterLight.x > 0.5 && _CMSwayParams.z < 0.5)
        {
            [loop] for (int j = 0; j < 8; j++)
            {
                float2 d = positionWS.xz - _CMFeet[j].xy;
                f.z += saturate(1.0 - dot(d, d) / max(_CMFeet[j].z * _CMFeet[j].z, 1e-3)) * (_CMFeet[j].w > 0.95 ? 1.0 : 0.3) * step((float)j, _CMFeetCount - 0.5);
            }
        }
        float p = saturate(f.z);
        o.y -= give + (1.0 - _CMGive.y) * (_CMSwayParams.y * p + 0.02 * p * sin(t * 25.0 + phase * 6.2831853)) * w * amp;   // the older sag + plank bounce: the feet do not follow that one
        // Water and light: the side ropes swing between their posts (WorldView adds up to 0.4 to the kind: how far from a post), more while the deck is pressed.
        float rope = saturate((sway.w - 5.0) * 2.5);
        o.xz += _CMWind.xy * (rope * amp * (0.045 + 0.05 * p) * (gust + 0.4) * sin(t * 1.9 + dot(positionWS.xz, float2(0.9, 0.7))));
    }
    return o;
}

// Hair / scarf / tabard wobble from UV4.y (no joints for them on the KayKit rig). Art supplies the weight; 0 = still.
float3 CMToonWobble(float3 positionWS, float weight)
{
    float amp = _CMSwayParams.x;
    if (weight <= 0.0 || amp <= 0.0) return float3(0.0, 0.0, 0.0);
    float t = _CMSwayParams.w;
    float3 o = float3(sin(t * 7.0 + positionWS.y * 3.0), 0.0, cos(t * 6.1 + positionWS.x * 2.7)) * 0.025;
    o.xz += _CMWind.xy * (0.03 * _CMWind.z);
    return o * saturate(weight) * amp;
}

// World position of a vertex in every pass: the plain transform plus the sway (world meshes with UV5) and the wobble.
float3 CMToonWorldPos(CMToonAttributes input)
{
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    if (_SwayOn > 0.5) positionWS += CMToonSwayOffset(positionWS, input.sway);
    if (_WobbleUV4Y > 0.5) positionWS += CMToonWobble(positionWS, input.outlineW.y);
    return positionWS;
}

// Water (_WaterFlow): stripes that fall down steep faces (the waterfall) and drift on flat ones, plus ripple rings where
// the force field has pressure (fighters wading, splashes). Lit-pass only.
half3 CMToonWater(half3 color, float3 positionWS, float3 normalWS)
{
    if (_WaterFlow <= 0.0) return color;
    float t = _CMSwayParams.w;
    float steep = 1.0 - saturate(abs(normalWS.y));
    float coord = steep > 0.5 ? positionWS.y * 1.6 + t * 1.8 * _WaterFlow
                              : dot(positionWS.xz, float2(0.7071, 0.7071)) * 1.2 - t * 0.35 * _WaterFlow;
    float stripe = step(0.82, frac(coord + 0.15 * sin(positionWS.x * 1.3 + positionWS.z * 0.9)));
    half3 light = saturate(color * 1.18h + 0.04h);
    if (_Finish.z < 0.5h) color = lerp(color, light, stripe * 0.85h);   // world finish 6 paints its own streaks (CMFallingWater)
    float p = saturate(CMForceAt(positionWS.xz).z);
    float ring = step(0.7, frac(p * 3.0 - t * 2.0)) * step(0.05, p);
    return lerp(color, light, ring * 0.6 * (1.0 - steep));
}

// Clip position of the lit, depth and normals passes: the displaced world position, plus the foam extrusion when the
// material sets _ExtrudePx (only the water look; other meshes may carry no UV2, so it is never read for them).
// A piece that goes as a whole (PieceGhost.cs) is not in its group's picture, and nothing else is in its own: all its corners lie in one
// point outside the picture. Its shadow stays (the shadow pass does not ask).
static const float4 CM_NOT_HERE = float4(2.0, 2.0, 2.0, 1.0);
bool CMToonNotHere(CMToonAttributes input)
{
    bool gone = CMGoneShare(input.outlineOS.w) > 0.0;
    return _Ghost > 6.5h ? !gone : gone;
}

float4 CMToonPositionCS(CMToonAttributes input)
{
    if (CMToonNotHere(input)) return CM_NOT_HERE;
    float3 positionWS = CMToonWorldPos(input);
    float4 positionCS = CMOwnNear(TransformWorldToHClip(positionWS), positionWS, _OwnNear);
    if (_ExtrudePx > 0.0 && dot(input.extrudeOS, input.extrudeOS) > 0.25)
        positionCS = CMToonPushPx(positionCS, input.extrudeOS, _ExtrudePx);
    return positionCS;
}

// The light of the hatch (FxScene.HatchLightAt / HatchLightGlow, set by CombatFx): one soft lamp where the egg breaks and where the young
// kaiju grows up. It falls on stones, paving and fighters, strongest on the sides turned to it. Strength 0 = none (every other moment).
float4 _CMHatchAt;     // xyz where it is, w how far it reaches (u)
float4 _CMHatchGlow;   // rgb its colour (linear), w its strength

half3 CMToonHatchLight(half3 albedo, float3 positionWS, float3 normalWS)
{
    float3 to = _CMHatchAt.xyz - positionWS;
    float d2 = dot(to, to);
    float fall = saturate(1.0 - d2 / max(0.01, _CMHatchAt.w * _CMHatchAt.w));
    float turned = saturate(0.3 + 0.7 * dot(normalWS, to) / sqrt(max(1e-4, d2)));
    return (albedo * 0.75h + 0.1h) * (half3)_CMHatchGlow.rgb * (half)(fall * fall * turned * _CMHatchGlow.w);
}

// Height fog below the islands (environment kit v3: starts at y -3.5): 0 above _FogTop, _FogAmount at _FogBottom.
// Time of day: the fog colour comes from CMTodFogColor (the preset's void colour and gradient, stars and moon where
// the fog is full); with every time-of-day global at 0 it is exactly _FogColor, as before.
half3 CMToonFog(half3 color, float3 positionWS)
{
    float f = _FogAmount * saturate((_FogTop - positionWS.y) / max(1e-3, _FogTop - _FogBottom));
    if (f <= 0.0) return color;
    return lerp(color, CMTodFogColor(_FogColor.rgb, positionWS, (half)f), f);
}

// b14 polish (team read from above): a top-facing fixed-colour pixel (vertex-colour mode, code 0) mixed _TeamTopTint
// toward the team cloth, ramping in from N.y 0.70 to 0.86 (head and helmet tops, shoulders, pack lids; never faces or
// sides). Team channels, glows and the textured pilots are untouched.
half3 CMToonTeamTop(half3 albedo, half4 col, float3 normalWS)
{
    if (_TeamTopTint <= 0.0h || _ColorMode < 0.5) return albedo;
    if (CMToonMaskCode(col.a) != 0) return albedo;
    half t = _TeamTopTint * (half)smoothstep(0.70, 0.86, normalWS.y);
    return lerp(albedo, _TeamCloth.rgb, t);
}

// ClearKnot.cs: a painted fighter's pack and broad back in his team's cloth colour, as light and dark as they are painted; not from below. _BackMap has
// nothing on a face, hair, hand or weapon.
TEXTURE2D(_BackMap);
half3 CMToonBack(half3 albedo, half4 col, float2 uv, float3 normalWS)
{
    if (CMToonMaskCode(col.a) != 0) return albedo;
    half t = _BackTint * SAMPLE_TEXTURE2D(_BackMap, sampler_BaseMap, uv).r * (half)smoothstep(-0.1, 0.5, normalWS.y);
    half3 srgb = LinearToSRGB(albedo), cloth = LinearToSRGB(_TeamCloth.rgb);
    half light = max(srgb.r, max(srgb.g, srgb.b)) / max(max(cloth.r, max(cloth.g, cloth.b)), 1e-4h);
    return lerp(albedo, SRGBToLinear(saturate(cloth * light)), t);
}

// b14 polish: the Kaiju type glow. A soft fresnel band (wider and softer than the hard team rim, inside it) and a pattern
// that differs in SHAPE per type, so the type reads without hue (colour-blind safe): 1 GROVE leafy crest on the top
// surfaces, 2 BRUTE separate back plates, 3 TIMBER horizontal bark bands, 4 MIRE mist spots, 5 ELDER a spine ridge.
// Patterns run in object space measured in world units (they ride with the body, no crawl when it walks).
float CMToonKaijuHash(float3 c)
{
    return frac(sin(dot(c, float3(12.9898, 78.233, 37.719))) * 43758.5453);
}

// b15 view polish: the parts models' fresnel weight (KaijuTypeLook.PartsFresnel mirrors it; a test reads both).
#define CM_KAIJU_PARTS_FRESNEL 0.50
// b15 view polish r2 (Editor review round 2: the round-1 lift washed the Kaiju pale, 8..47% of body pixels clipped, and
// at Night they stayed as bright as Day). The Kaiju takes this share of the time-of-day grade (KaijuTypeLook.TodShare)
// and its toned albedo never passes CM_KAIJU_TONE_MAX in any channel (KaijuTypeLook.ToneMax), so no band can clip.
#define CM_KAIJU_TOD_SHARE 0.5
#define CM_KAIJU_TONE_MAX 0.92

// 1 on a Kaiju (_KaijuTone.a above 0), else 0.
half CMToonKaijuW() { return step(0.001h, _KaijuTone.a); }

// The Kaiju's identity tone (KaijuTypeLook.Tone mirrors it): saturation about the linear luma, a tint, then a hue-kept
// cap at CM_KAIJU_TONE_MAX. Fixed colours only (vertex code 0): the team plates, crystals and glows keep their colour,
// so the side still reads. Identity off a Kaiju.
half3 CMToonKaijuTone(half3 albedo, half4 col)
{
    if (_KaijuTone.a <= 0.0h) return albedo;
    if (_ColorMode > 0.5 && CMToonMaskCode(col.a) != 0) return albedo;
    half l = dot(albedo, half3(0.2126h, 0.7152h, 0.0722h));
    half3 c = max(0.0h, l + (albedo - l) * _KaijuTone.a) * _KaijuTone.rgb;
    half m = max(c.r, max(c.g, c.b));
    return m > (half)CM_KAIJU_TONE_MAX ? c * ((half)CM_KAIJU_TONE_MAX / m) : c;
}

half3 CMToonKaijuGlow(half3 color, float3 normalWS, float3 viewDirWS, float3 positionWS)
{
    if (_KaijuGlow.a <= 0.0h) return color;
    float fres = 1.0 - saturate(dot(normalWS, normalize(viewDirWS)));
    float rimGlow = smoothstep(0.30, 0.78, fres);
    float sc = max(1e-4, length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20)));
    float3 p = TransformWorldToObject(positionWS) * sc;
    float up = normalWS.y;
    float pat = 0.0;
    int kind = (int)round(_KaijuPattern);
    if (kind == 1)
    {
        // leafy crest: scalloped leaf patches over every upward face
        float leaf = sin(p.x * 3.1) * sin(p.z * 3.1 + p.y * 1.7);
        pat = smoothstep(0.30, 0.55, up) * step(0.30, leaf);   // b14 final look: leaf patches, not the whole top (was -0.15: lime body)
    }
    else if (kind == 2)
    {
        // back plates: a grid of separate plates (gaps between them) on the upward faces
        float2 f = frac(p.xz * 1.35);
        float edge = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
        float2 id = floor(p.xz * 1.35);
        pat = step(0.40, up) * step(0.14, edge) * step(0.5, frac((id.x + id.y) * 0.5));   // b14 final look: every other plate (was all: orange body)
    }
    else if (kind == 3)
    {
        // bark bands: pale horizontal bands round the whole body
        pat = step(frac(p.y * 1.4), 0.30) * step(-0.35, up);
    }
    else if (kind == 4)
    {
        // mist spots: scattered round spots on the upper body
        float3 cell = floor(p * 2.2);
        float3 fr = frac(p * 2.2) - 0.5;
        pat = step(0.45, CMToonKaijuHash(cell)) * step(length(fr), 0.34) * step(-0.10, up);
    }
    else if (kind == 5)
    {
        // spine ridge: a band along the back (object x near 0) on the upward faces
        pat = smoothstep(0.35, 0.60, up) * step(abs(p.x), 0.42);
    }
    half k = (half)saturate(_KaijuGlow.a);
    half3 glow = _KaijuGlow.rgb;
    // b14 final look (seen in engine at night): pattern 0.80 -> 0.58 and fresnel 0.55 -> 0.32; at the old values the glow
    // swallowed the body (GROVE read as a lime blob, BRUTE as solid orange).
    color = lerp(color, glow, (half)(pat * 0.58) * k);
    // b15 view polish (Editor review item 1): a parts model (pattern 0: its plates and vents are modelled) has no painted
    // pattern to swallow the body, so its fresnel is stronger and starts a little further in (CMToonKaijuFresnel), which
    // separates the silhouette from the cream hill paving; the painted-pattern models keep the b14 0.32.
    half fw = kind == 0 ? (half)CM_KAIJU_PARTS_FRESNEL : 0.32h;
    rimGlow = kind == 0 ? smoothstep(0.22, 0.70, fres) : rimGlow;
    // b15 view polish r2: the edge leans TOWARD the type hue (was added on top: the added glow clipped the lit band)
    return lerp(color, glow, (half)(rimGlow * fw) * k);
}

// Time of day: how much of the grade a CM/Toon material skips. Characters and the Kaiju (rim strength above 0: world
// materials set 0, art direction 2.2) and crystals (lit multiplier above 1) are the bright layer and keep most of
// their Day value; the rest of the world takes the full grade.
half CMToonTodLift()
{
    return saturate(max(step(0.001h, _RimStrength), (_LitMultiplier - 1.0h) * 1.25h));
}

// Three tone bands (2.2): lit = base x 1.00, mid = base x _MidMultiplier, shadow = base x _ShadowMultiplier mixed
// _ShadowTintAmount toward _ShadowTint (Void Navy). band is 0 (shadow) .. 2 (lit); between whole numbers it is the
// hard smoothstep edge only.
half3 CMToonBandColor(half3 albedo, half band)
{
    half3 lit = saturate(albedo * _LitMultiplier);
    half3 mid = albedo * _MidMultiplier * _MidRatio.rgb;
    half3 shadow = lerp(albedo * _ShadowMultiplier * _ShadowRatio.rgb, _ShadowTint.rgb, _ShadowTintAmount);
    return band <= 1.0h ? lerp(shadow, mid, band) : lerp(mid, lit, band - 1.0h);
}

// N.L to a band with hard edges: > _LitThreshold lit, _ShadowThreshold.._LitThreshold mid, below shadow.
half CMToonBand(float ndl)
{
    half w = _BandSoftness * 0.5h;
    return smoothstep(_ShadowThreshold - w, _ShadowThreshold + w, ndl) + smoothstep(_LitThreshold - w, _LitThreshold + w, ndl);
}

// Clip-space inverted hull of constant screen width (2.3): _OutlinePx pixels at 1080p, scaled with the vertical
// resolution, so the offset in NDC is _OutlinePx * 2 / 1080 vertically whatever the target size, and the horizontal
// offset is corrected by the aspect. Width does not change with distance or perspective.
float4 CMToonOutlinePositionCS(CMToonAttributes input)
{
    if (CMToonNotHere(input)) return CM_NOT_HERE;
    // _OutlineSource: 0 the vertex normal (smooth meshes), 1 away from the pivot (convex primitives with split normals,
    // so the hull has no gaps at the corners), 2 the UV3 direction (chunk meshes write each box corner's direction).
    // 3 (art refresh 2): the smoothed direction in TANGENT.xyz, which skinning deforms (characters and Kaiju).
    float3 dirOS = _OutlineSource > 2.5 ? input.tangentOS.xyz
                 : _OutlineSource > 1.5 ? input.outlineOS.xyz : (_OutlineSource > 0.5 ? input.positionOS.xyz : input.normalOS);
    float3 at = CMToonWorldPos(input);   // same displaced position as the fill
    // Beside a see-through strip one looks at stones from inside. There the hull lies in the very plane of the painted inside, and won by chance in
    // whole dark triangles: it is laid a little behind it (straight away from the lens, so its place on the screen is the same).
    if (_Ghost > 0.5h && _Ghost < 1.5h) at += (at - _WorldSpaceCameraPos) * 0.015;
    float4 positionCS = TransformWorldToHClip(at);
    float3 dirWS = TransformObjectToWorldDir(dirOS, true);
    float2 dirCS = mul((float3x3)GetWorldToHClipMatrix(), dirWS).xy;
    float len = length(dirCS);
    if (len > 1e-6)
    {
        half w = _OutlineWeightUV4 > 0.5 ? saturate(input.outlineW.x) : 1.0h;
        float2 offset = dirCS / len * (_OutlinePx * CMToonOutlineMask(input.color) * w * 2.0 / 1080.0);
        offset.x *= _ScreenParams.y / _ScreenParams.x;
        positionCS.xy += offset * positionCS.w;
    }
    return positionCS;
}

// World polish 1: one hull, two lines. A corner whose line points away from the middle of the body (seen on the screen) belongs to the
// silhouette: it takes the team's colour (outer 1), a little wider, and is laid behind the body, so where the body goes on behind it (an
// arm before the chest, the chin, a belt) it is hidden. A corner that points inwards keeps the thin dark line (outer 0). Never pushed
// below the fighter's own height over the ground, or the ground would hide the line round the feet. No pass and no draw of its own.
float4 CMToonFighterLineCS(CMToonAttributes input, out half outer)
{
    float3 positionWS = CMToonWorldPos(input), dirWS = TransformObjectToWorldDir(input.tangentOS.xyz, true);
    float4x4 toWorld = GetObjectToWorldMatrix();
    float3 rel = positionWS - float3(toWorld._m03, toWorld._m13, toWorld._m23), right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
    float2 from = float2(dot(rel, right) / 0.55, dot(rel - float3(0.0, _LineBody.y, 0.0), up) / 0.75), dir = float2(dot(dirWS, right), dot(dirWS, up));
    float far = max(length(from), 1e-4);
    dir /= max(length(dir), 1e-4);
    outer = (half)smoothstep(-0.6, -0.1, dot(dir, from) / far * min(1.0, 2.0 * far));

    float4 positionCS = TransformWorldToHClip(positionWS);
    float2 dirCS = mul((float3x3)GetWorldToHClipMatrix(), dirWS).xy;
    float len = length(dirCS);
    if (len > 1e-6)
    {
        half w = _OutlineWeightUV4 > 0.5 ? saturate(input.outlineW.x) : 1.0h;
        float2 offset = dirCS / len * ((_OutlinePx + _LineBody.w * outer) * CMToonOutlineMask(input.color) * w * 2.0 / 1080.0);
        offset.x *= _ScreenParams.y / _ScreenParams.x;
        positionCS.xy += offset * positionCS.w;
    }
    float behind = min(_LineBody.z, 0.9 * max(0.0, rel.y - _LineBody.x - 0.04)) * outer;
    positionCS = CMOwnNear(positionCS, positionWS, _OwnNear - behind);
    return positionCS;
}

#endif // CM_TOON_COMMON_INCLUDED
