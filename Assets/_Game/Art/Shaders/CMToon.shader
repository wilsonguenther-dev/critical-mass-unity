// CM/Toon (V-01): the one shared flat shader for characters, Kaiju, props and structures (U-008), to the art
// direction of 2026-11-12 (sections 2.2 and 2.3): three tone bands with hard edges on the main light (lit x 1.00, mid
// x 0.84, shadow x 0.66 mixed 12% toward Void Navy, so never black), cast shadows put a pixel on its shadow band,
// top-facing surfaces sit one band lighter, vertex-colour team mask (red channel), hard rim in the team colour
// (characters only: props and structures set _RimStrength 0), and a Void Navy inverted-hull outline of CONSTANT SCREEN
// WIDTH set per material (_OutlinePx at 1080p: 3 characters, 2.5 props, 2 structures). Main light only: no additional
// lights, no ambient probe, no highlights, no probes, no fog. Defaults are the bible core palette (p05); they are
// starting values, tuned only through a U-### entry. Art import (2026-11-12): _ColorMode 1 reads the Blender art's
// vertex colour with its alpha mask codes and team-glow contract (CMToonCommon.hlsl), and the DepthOnly and DepthNormals
// passes put CM/Toon objects into the depth and normals textures. Art refresh 2: face decal (_DecalOn, _FaceTex on
// UV0), Kaiju _Berserk darkening of fixed colours, per-vertex outline weight (UV4.x) so faces carry no hull.
// Arena night life 1 (2026-11-13): the lit pass takes the global time-of-day grade (CMTimeOfDay.hlsl; all 0 = Day);
// self-lit glows (mask codes 1, 2, 3, 5, 6, 7) never do, so team markers and glows read the same at every time of day.
// World reactions (2026-11-12): every pass (lit, outline, shadow caster, depth, depth normals) places the vertex with the
// same CMToonWorldPos (CMToonCommon.hlsl: wind + force-field sway from UV5 when _SwayOn, UV4.y wobble when _WobbleUV4Y),
// so the bent silhouette, its outline hull and its shadow agree; the shadow caster has its own vertex for that reason.
// Shader model 3.0 for the vertex texture fetch of the force field.
Shader "CM/Toon"
{
    Properties
    {
        _BaseColor ("Base Color (Warm Cream)", Color) = (0.968627, 0.941176, 0.898039, 1)
        _TeamColor ("Team Color (Azure Team)", Color) = (0.086275, 0.780392, 0.850980, 1)
        _MidMultiplier ("Mid Band Multiplier", Range(0, 1)) = 0.84
        _ShadowMultiplier ("Shadow Band Multiplier", Range(0, 1)) = 0.66
        _ShadowTint ("Shadow Tint (Void Navy)", Color) = (0.094118, 0.137255, 0.231373, 1)
        _ShadowTintAmount ("Shadow Tint Amount", Range(0, 1)) = 0.12
        _LitThreshold ("Lit Threshold (N.L)", Range(-1, 1)) = 0.35
        _ShadowThreshold ("Shadow Threshold (N.L)", Range(-1, 1)) = -0.05
        _BandSoftness ("Band Edge Width (N.L)", Range(0, 0.2)) = 0.02
        _TopBandLift ("Top Face Band Lift", Range(0, 1)) = 1
        _OutlineColor ("Outline Color (Void Navy)", Color) = (0.094118, 0.137255, 0.231373, 1)
        _OutlinePx ("Outline Width (px at 1080p)", Range(0, 8)) = 3
        _OutlineSource ("Outline Direction (0 normal, 1 from pivot, 2 UV3, 3 tangent)", Range(0, 3)) = 0
        _RimWidth ("Rim Width", Range(0, 1)) = 0.25
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.6
        _ColorMode ("Colour Source (0 team mask in vertex red, 1 vertex colour + alpha mask codes)", Range(0, 1)) = 0
        _TeamCloth ("Team Cloth (target, code 8)", Color) = (0.164706, 0.584314, 0.682353, 1)
        _TeamGlow ("Team Glow (target, codes 5 6)", Color) = (0.309804, 0.890196, 0.941176, 1)
        _TeamDark ("Team Dark (target, code 4)", Color) = (0.164706, 0.215686, 0.301961, 1)
        _DefaultCloth ("Authored Cloth (code 8)", Color) = (0.164706, 0.584314, 0.682353, 1)
        _DefaultGlow ("Authored Glow (codes 5 6)", Color) = (0.309804, 0.890196, 0.941176, 1)
        _DefaultDark ("Authored Dark (code 4)", Color) = (0.164706, 0.215686, 0.301961, 1)
        _TeamMarker ("Team Marker Light (target, code 3)", Color) = (0.152941, 0.972549, 0.972549, 1)
        _TeamMarkerDark ("Team Marker Dark (target, code 7)", Color) = (0.262745, 0.760784, 0.772549, 1)
        _DefaultMarker ("Authored Marker Light (code 3)", Color) = (0.152941, 0.972549, 0.972549, 1)
        _DefaultMarkerDark ("Authored Marker Dark (code 7)", Color) = (0.262745, 0.760784, 0.772549, 1)
        _LitMultiplier ("Lit Band Multiplier", Range(0, 3)) = 1
        _MidRatio ("Mid Band Ratio (per channel)", Color) = (1, 1, 1, 1)
        _ShadowRatio ("Shadow Band Ratio (per channel)", Color) = (1, 1, 1, 1)
        _ReceiveShadows ("Cast Shadows Drop The Band", Range(0, 1)) = 1
        _FogColor ("Height Fog Colour", Color) = (0.705882, 0.854902, 0.933333, 1)
        _FogTop ("Height Fog Top (y)", Float) = -3.5
        _FogBottom ("Height Fog Full (y)", Float) = -10
        _FogAmount ("Height Fog Amount", Range(0, 1)) = 0
        _ExtrudePx ("UV2 Extrusion (px at 1080p, foam)", Range(0, 32)) = 0
        [Toggle] _DecalOn ("Face Decal (UV0, alpha mix)", Float) = 0
        [NoScaleOffset] _FaceTex ("Face Decal", 2D) = "black" {}
        [NoScaleOffset] _BaseMap ("Base Colour (textured pilot: rgb colour, alpha team mask 0 / 0.5 cloth / 1 glow)", 2D) = "white" {}
        _NoMask ("The base colour has no alpha", Float) = 0
        _Berserk ("Berserk (fixed colours darken)", Range(0, 1)) = 0
        _BerserkMul ("Berserk Multiplier (sRGB)", Vector) = (0.82, 0.56, 0.78, 1)
        _BerserkTint ("Berserk Tint (Corruption)", Color) = (0.556863, 0.247059, 0.819608, 1)
        _BerserkTintAmount ("Berserk Tint Amount", Range(0, 1)) = 0.15
        [Toggle] _OutlineWeightUV4 ("Outline Weight From UV4.x", Float) = 0
        [Toggle] _SwayOn ("World Sway From UV5 (pivot xz, weight, kind)", Float) = 0
        _WaterFlow ("Water Flow (stripes and ripple rings; 0 off)", Range(0, 2)) = 0
        [Toggle] _WobbleUV4Y ("Wobble Weight From UV4.y (hair, scarf, tabard)", Float) = 0
        _SmoothNormals ("Smoothed Normals From UV3 (characters, 0 imported)", Range(0, 1)) = 0
        _KaijuGlow ("Kaiju Type Glow (rgb hue, a strength; 0 off)", Color) = (0, 0, 0, 0)
        _HitFlash ("Hit Flash (rgb colour, a share; CombatFx flash copies only)", Vector) = (1, 1, 1, 0)
        _KaijuPattern ("Kaiju Glow Pattern (0 none, 1 crest, 2 plates, 3 bands, 4 spots, 5 spine)", Range(0, 5)) = 0
        _KaijuTone ("Kaiju Tone (rgb tint, a saturation; a 0 = not a Kaiju)", Vector) = (1, 1, 1, 0)
        _GrainAmount ("Paint Grain (scenery copies only; 0 off)", Range(0, 1)) = 0
        _CrystalRed ("Painted Blue Crystals In Red (the red Miner)", Range(0, 1)) = 0
        _CarriedGear ("Carried By A Fighter (no see-through window in it)", Range(0, 1)) = 0
        _Ghost ("See-Through Stone (0 none, 1 without the strip, 2 the strip, 3 both, 4 the egg, 5 and 6 a kaiju, 7 a piece; StoneGhost, BodyGhost, PieceGhost)", Range(0, 7)) = 0
        _GhostSrc ("See-Through Stone: Blend Source", Float) = 1
        _GhostDst ("See-Through Stone: Blend Destination", Float) = 0
        _GhostCull ("Lit Pass: Cull (2 back; 0 beside a see-through strip, whose stones would show hollow)", Float) = 2
        _HullCull ("Outline Pass: Cull (1 front, 2 back)", Float) = 1
        _HullMask ("Outline Pass: Colour Mask", Float) = 15
        _Finish ("World finish: worn edges, cliff, 1 water 2 clouds, own line (0 off)", Vector) = (0, 0, 0, 0)
        _LineInside ("Fighter Line Inside The Body (rgb, a 1 = on; the outline colour is then the outer line)", Color) = (0, 0, 0, 0)
        [NoScaleOffset] _KaijuGlowMap ("Grown Kaiju Light (alpha: stone and hide)", 2D) = "black" {}
        [NoScaleOffset] _KaijuCorruptMap ("Grown Kaiju Corruption (when, purple, dark)", 2D) = "black" {}
        _KaijuLook ("Grown Kaiju: 1 = its painted body, corruption 0..1", Vector) = (0, 0, 0, 0)
        _KaijuLookGlow ("Grown Kaiju Crystals (sRGB, a 1 = on)", Vector) = (0, 0, 0, 0)
        _KaijuLookLight ("Grown Kaiju Brightest Facets (sRGB, a 1 = on)", Vector) = (0, 0, 0, 0)
        _KaijuLookTone ("Grown Kaiju Stone And Hide (tint, a saturation)", Vector) = (1, 1, 1, 1)
        _LineBody ("Fighter Line: feet, middle over the root, behind, wider px", Vector) = (0, 1, 0, 0)
        _OwnNear ("Own Fighter: depth laid nearer to the lens (PlayerOnTop)", Float) = 0
        [NoScaleOffset] _BackMap ("Packs And Broad Backs (ClearKnot)", 2D) = "black" {}
        _BackTint ("Team Share On Packs And Broad Backs (ClearKnot)", Range(0, 1)) = 0
        _TeamTopTint ("Team Tint On Top-Facing Fixed Colours (characters: headgear, shoulders)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        // Pass 0: the lit flat colour.
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_GhostSrc] [_GhostDst]   // One Zero but on see-through stone
            Cull [_GhostCull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CMToonForwardVertex
            #pragma fragment CMToonForwardFragment

            // Main light shadow attenuation feeds the ramp test.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            // Only materials with a base map enable it (the new fighters and kaiju); the variant is kept in players by
            // Resources/Toon/CMToonArtTex.mat. Without that file they lose their picture in a build, not in the Editor.
            #pragma shader_feature_local _CMTOON_BASEMAP

            #include "CMToonCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CMWaterLight.hlsl"
            #include "CMBackdrop.hlsl"

            struct CMToonForwardVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv0        : TEXCOORD2;
                float3 grainWS    : TEXCOORD3;   // world finish 3: before sway, so the paint stays on a bending surface
                half2  air        : TEXCOORD4;   // water and light: cloud shadow, light on the hill (0 on fighters)
                half4  color      : COLOR;
                nointerpolation float owner : TEXCOORD5;   // whose it is (FadeOwner.cs)
            };

            CMToonForwardVaryings CMToonForwardVertex(CMToonAttributes input)
            {
                CMToonForwardVaryings output;
                output.owner = input.outlineOS.w;
                output.positionCS = CMToonPositionCS(input);
                output.positionWS = CMToonWorldPos(input);
                output.grainWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(CMToonSmoothNormalOS(input));
                output.color = input.color;
                output.air = _RimStrength > 0.0h ? half2(0.0h, 0.0h) : CMWlAir(output.positionWS);
            #if defined(_CMTOON_BASEMAP)
                output.uv0 = input.uv0;
            #else
                output.uv0 = _DecalOn > 0.5 || _Finish.x > 0.0h ? input.uv0 : float2(0, 0);
                if (_Finish.y > 0.0h) output.uv0 = float2(0, input.outlineW.y);                              // depth below the island's edge
                else if (_Finish.z > 0.5h && _Finish.z < 1.5h) output.uv0 = float2(0, input.sway.z);          // height in the waterfall
            #endif
                return output;
            }

            half4 CMToonForwardFragment(CMToonForwardVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half ghost, opacity = CMToonGhost(input.positionWS, input.owner, ghost);
                bool stone = _Ghost > 0.5h && _Ghost < 3.5h;
                bool inner = stone && IS_FRONT_VFACE(facing, false, true);   // the inside of a stone that is cut by the strip, else its lines' hull shows as dark slabs
                bool cut = CMToonGhostCut(ghost) || (inner && _Ghost > 1.5h && ghost >= 0.004h);

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetCameraPositionWS() - input.positionWS;

                half3 albedo;
                half selfLit = 0.0h;
                if (_ColorMode > 0.5) CMToonVertexColour(input.color, albedo, selfLit);
                else albedo = lerp(_BaseColor.rgb, _TeamColor.rgb, input.color.r);
            #if defined(_CMTOON_BASEMAP)
                half3 kaijuLight = half3(0.0h, 0.0h, 0.0h);
                [branch] if (_KaijuLook.x > 0.5h) CMToonKaijuLook(input.uv0, albedo, kaijuLight);
                else
                {
                    CMToonBaseMapColour(input.uv0, albedo, selfLit);
                    // The young kaiju's crystals (code 2; blue 0 = every face of the hatchling's crystals and eyes; green 0 = an eye, left as painted) in the colour of whoever it belongs to (KaijuLook.ApplyCrystals); a 0 = as painted.
                    [branch] if (_KaijuLookGlow.a > 0.5h && _ColorMode > 0.5 && input.color.g > 0.5h && (CMToonMaskCode(input.color.a) == 2 || input.color.b < 0.5h)) albedo = CMToonKaijuCrystals(albedo);
                    // The frightened baby's crystals and eyes go purple (KaijuLook.SetFear).
                    [branch] if (_KaijuLook.y > 0.0h && _ColorMode > 0.5 && (CMToonMaskCode(input.color.a) == 2 || input.color.b < 0.5h)) albedo = CMToonKaijuFear(albedo);
                }
                if (_ColorMode > 0.5 && CMToonMaskCode(input.color.a) == 2) selfLit = 1.0h;   // a painted crystal: its own colours, lit by itself
            #endif
                // b14 polish (team read from above): top-facing fixed colours (helmet / hair tops, shoulders) lean toward the
                // team cloth so the team reads from the 55-degree camera without repainting. Characters only (ArtMaterials).
                albedo = CMToonTeamTop(albedo, input.color, normalWS);
            #if defined(_CMTOON_BASEMAP)
                [branch] if (_BackTint > 0.0h) albedo = CMToonBack(albedo, input.color, input.uv0, normalWS);
            #endif
                albedo = CMToonDecal(albedo, input.uv0);
                // b15 view polish r2: the Kaiju's saturated identity colour at a mid value, never clipping (CMToonKaijuTone)
                albedo = CMToonKaijuTone(albedo, input.color);
                half kaijuW = CMToonKaijuW();
                // World finish 3: brush strokes and cracks on stone, wood and cliff. Team colours (mask codes) take half, glows none.
                float3 dpx = ddx(input.grainWS), dpy = ddy(input.grainWS);
                // See-through stone is one light, even stone: no dark side, no team's colour. Most of the strip is nothing else, so nothing else is worked out for it (here, after the last picture that is read without a given size).
                half even = stone ? saturate(2.0h * ghost) : 0.0h;
                [branch] if (cut)
                {
                    discard;
                    return half4(0.0h, 0.0h, 0.0h, 0.0h);
                }
                float windowEdge = CMToonFade(input.positionWS, 0.0, input.owner);   // what stands before a hidden body is opened in a clean window
                [branch] if (even > 0.995h)
                    return half4(CMToonFog(CMTodGrade(half3(0.42h, 0.40h, 0.36h), 1.0h, CMToonTodLift()), input.positionWS), opacity);
                half grain = 1.0h;
                [branch] if (_GrainAmount > 0.0h)
                {
                    half share = selfLit > 0.5h ? 0.0h : (CMToonMaskCode(input.color.a) == 0 ? 1.0h : 0.5h);
                    // The stone floor of the hill is where fighters stand and are read: it keeps only a third of its strokes and cracks.
                    float2 fromHill = input.grainWS.xz - _CMHillFloor.xy;
                    [branch] if (normalWS.y > 0.7 && dot(fromHill, fromHill) < _CMHillFloor.z)
                    {
                        share *= _CMHillFloor.w;
                        // Its grass ring is painted in the same leaf dabs as the ground's grass, not one flat green.
                        [branch] if (albedo.g > albedo.r * 1.25h && CMToonMaskCode(input.color.a) == 0) albedo *= 0.84h + 0.32h * CMSheet(input.grainWS, normalWS, dpx, dpy, 2.6).g;
                    }
                    grain = CMGrain(input.grainWS, normalWS, dpx, dpy, _GrainAmount * share);
                    albedo *= grain;
                }
                // The inside of a cut stone: the same stone, painted as it is, neither in the sun nor in the dark.
                [branch] if (inner)
                {
                    half3 in1 = selfLit > 0.5h ? albedo : CMTodGrade(CMToonBandColor(albedo, 1.0h), 0.5h, CMToonTodLift());
                    return half4(CMToonFog(in1, input.positionWS), 1.0h);
                }
                // World finish 6: worn edges, the island's sides, falling water (CMFinish.hlsl); still before the light bands.
                [branch] if (_Finish.x > 0.0h && selfLit < 0.5h) albedo = CMWornEdge(albedo, input.uv0, grain, _Finish.x);
                [branch] if (_Finish.y > 0.0h) albedo = lerp(albedo, CMCliff(albedo, input.grainWS, normalWS, dpx, dpy, input.uv0.y), _Finish.y);
                [branch] if (_Finish.z > 0.5h && _Finish.z < 1.5h)
                {
                    albedo = CMFallingWater(input.grainWS, input.uv0.y, _CMSwayParams.w, dpx, dpy);   // (not drawn with water and light: the sprites pour instead)
                }

                // What the match has left on the floors that are models: the hill's stone, the bridges' planks. Scenery's flat tops at the
                // height of the ground only; a team's colour keeps most of itself, leaves and bodies all.
                [branch] if (_CMWearRect.z > 0.0 && normalWS.y > 0.7 && _ColorMode > 0.5 && _OutlineSource < 2.5 && _RimStrength <= 0.0h && kaijuW <= 0.0h && _SwayOn < 0.5 && selfLit < 0.5h)
                {
                    float2 floorAt = float2(input.positionWS.x, -input.positionWS.z);
                    half4 left = SAMPLE_TEXTURE2D_LOD(_CMWearTex, sampler_CMWearTex, (floorAt - _CMWearRect.xy) * _CMWearRect.zw, 0);
                    [branch] if (CMAnyMark(left) && abs(CMAboveGround(input.positionWS)) < 0.30)
                    {
                        half grass = step(max(albedo.r, albedo.b) * 1.25h, albedo.g), planks = (1.0h - grass) * step(albedo.b * 3.4h, albedo.r);
                        albedo = CMBattleGround(albedo, floorAt, left, 0.5h, grass, half3(1.0h, 1.0h, 1.0h), planks, CMToonMaskCode(input.color.a) == 0 ? 1.0h : 0.35h);
                    }
                }

                // The corruption island and the stain round the egg (CMCorrupt.hlsl): scenery only, team colours and glows keep theirs.
                [branch] if (_CMSpoilt.w + _CMStain.w > 0.0 && _ColorMode > 0.5 && _OutlineSource < 2.5 && _RimStrength <= 0.0h && kaijuW <= 0.0h && selfLit < 0.5h && CMToonMaskCode(input.color.a) == 0)
                {
                    albedo = CMSpoiltScenery(albedo, CMSpoiltShare(input.positionWS.xz));
                    half stain = CMStainShare(input.positionWS.xz);
                    [branch] if (stain > 0.0h)
                    {
                        half on = smoothstep(0.55h, 0.8h, (half)normalWS.y) * (half)step(input.positionWS.y, 2.2);   // the paving
                        if (_SwayOn < 0.5) on = max(on, CMStainClimb(input.positionWS.xz, CMAboveGround(input.positionWS)));   // and up the stones, never the leaves
                        albedo = CMStainedStone(albedo, stain * on);
                    }
                }

                // Handles cascades and screen-space shadows itself.
                // A kaiju's shadow is cast by a coarse body of its own, which lies up to a hand in front of the fine one: on a plate the sun only
                // grazes, its texels (4 cm) showed as saw teeth and rows of little triangles. So a kaiju asks 12 cm further out: no further
                // texture read, and what its chin and arms cast on it stays. Everything else asks where it is.
                float3 shadowAt = input.positionWS + (kaijuW > 0.0h ? 0.06 : 0.0) * (normalWS + _MainLightPosition.xyz);
                float4 shadowCoord = TransformWorldToShadowCoord(shadowAt);
                Light mainLight = GetMainLight(shadowCoord);
                // Three bands from N.L; a cast shadow drops the pixel to the shadow band; a top-facing surface is one
                // band lighter (2.2 bevel rule: tops exactly one band lighter than their sides).
                float ndl = dot(normalWS, mainLight.direction);
                // In a cast shadow a floor (planks, the hill, the base yards) is not lifted: it used to lose one band only, 8 % on the
                // screen beside the ground's 20 %, so a shadow stopped at the edge of the grass and who stood on planks seemed to float.
                // Fighters and the kaiju keep their lift: they stay the brightest thing in the shade.
                half cast = lerp(1.0h, step(0.5, mainLight.shadowAttenuation), _ReceiveShadows);
                half band = CMToonBand(ndl) * cast;
                band = min(2.0h, band + _TopBandLift * smoothstep(0.65, 0.75, normalWS.y) * max(cast, (half)CMToonIsBody()));
                [branch] if (stone) band = max(band, (half)CMGhostNear(input.positionWS));   // beside the strip one looks into the building: no stone in there is left in the dark
                // b15 world look: fighters and the Kaiju (rim above 0) lift their shadow and mid bands (characters are the
                // brightest layer at every time of day; three tones stay distinct).
                // b15 view polish r2: the Kaiju keeps its rim (team edge) but not the character band fill and gain (they
                // washed it pale and clipped it in round 1)
                half charW = step(0.001h, _RimStrength) * (1.0h - kaijuW);
                band = CMTodCharacterBand(band, charW);
                half3 lit = CMToonBandColor(albedo, band);
                // Time of day (CMTimeOfDay.hlsl): key and shadow tint by band, sky fill, moon rim on world solids.
                // b15 view polish r2: the Kaiju takes CM_KAIJU_TOD_SHARE of the grade (lit by night, still clear)
                half todLift = CMToonTodLift() * (1.0h - (half)CM_KAIJU_TOD_SHARE * kaijuW);
                lit = CMTodGrade(lit, band * 0.5h, todLift);
                lit = CMTodCharacterGain(lit, charW);
                lit = CMTodRim(lit, normalWS, viewDirWS, mainLight.direction, todLift);
                // Water and light: warm sun, cool shade, clouds passing. Scenery only: fighters, the kaiju, crystals and team colours keep theirs.
                [branch] if (_CMWaterLight.x > 0.5 && _ColorMode > 0.5 && _OutlineSource < 2.5 && _RimStrength <= 0.0h && kaijuW <= 0.0h && _LitMultiplier <= 1.0h && CMToonMaskCode(input.color.a) == 0)
                    lit = CMWlLight(lit, saturate(band * 0.5h), input.air);

                // Hard rim in the team colour.
                float rim = 1.0 - saturate(dot(normalWS, normalize(viewDirWS)));
                half rimMask = rim > (1.0 - _RimWidth) ? 1.0 : 0.0;
                half3 color = lerp(lit, _TeamColor.rgb, rimMask * _RimStrength);
                // b14 polish: the Kaiju's type glow (soft fresnel + a per-type pattern; _KaijuGlow.a 0 everywhere else).
                color = CMToonKaijuGlow(color, normalWS, viewDirWS, input.positionWS);

                // Glows are self-lit: unshaded, no rim.
                color = selfLit > 0.5h ? albedo : color;
            #if defined(_CMTOON_BASEMAP)
                color += kaijuLight;
            #endif
                color = CMToonWater(color, input.positionWS, normalWS);
                [branch] if (_CMHatchGlow.w > 0.0 && selfLit < 0.5h) color += CMToonHatchLight(albedo, input.positionWS, normalWS);
                color = lerp(color, _HitFlash.rgb, saturate(_HitFlash.a));   // px impact pop: the unshaded hit flash
                color *= 0.5h + 0.5h * (half)smoothstep(0.03, 0.07, windowEdge);   // a dark line round the window: it is meant, not a fault
                [branch] if (_Ghost > 5.5h && _Ghost < 6.5h) color *= 1.0h - 0.6h * CMGrown(input.positionWS).y;   // and round the grown kaiju's
                if (stone) color = lerp(color, CMTodGrade(half3(0.42h, 0.40h, 0.36h), 1.0h, todLift), even);
                [branch] if (_Ghost > 3.5h && _Ghost < 4.5h)   // the egg: what shines on it stays to be seen
                {
                    half shines = selfLit;
                #if defined(_CMTOON_BASEMAP)
                    shines = max(shines, saturate(2.0h * max(kaijuLight.r, max(kaijuLight.g, kaijuLight.b))));
                #endif
                    opacity = max(opacity, 1.0h - ghost * (1.0h - 0.40h * shines));
                }
                float3 fogAt = input.positionWS;
                [branch] if (_Finish.y > 0.0h && input.uv0.y > 19.5) fogAt.y *= 0.30;   // the heavy rock keeps its dark foot: a third of the haze of the drop
                [branch] if (_Finish.y > 0.0h && _CMWaterLight.x > 0.5 && fogAt.y < -0.6) fogAt.y -= CMWlRise(fogAt) * (float)saturate((-0.6 - fogAt.y) * 0.8);   // mist climbs the rock
                color = CMToonFog(color, fogAt);
                [branch] if (_Finish.z > 1.5h && input.positionWS.y < -8.0)
                {
                    [branch] if (_CMWaterLight.x > 0.5) color = CMWlClouds(color, input.positionWS, viewDirWS);
                    else color = CMQuietClouds(color, input.positionWS - float3(_CMWind.x, 0.0, _CMWind.y) * (_CMSwayParams.w * 0.45 * _CMLife * saturate(_CMSwayParams.x)));
                    [branch] if (_CMBackdrop.x > 0.5) color = CMBdFloor(color, input.positionWS, GetCameraPositionWS(), mainLight.direction);
                }
                return half4(color, opacity);
            }
            ENDHLSL
        }

        // Pass 1: the inverted hull outline, constant screen width (CMToonOutlinePositionCS).
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull [_HullCull]   // Front; see-through stone lays its depth with this pass first: Back, no colour
            ColorMask [_HullMask]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CMToonOutlineVertex
            #pragma fragment CMToonOutlineFragment

            #include "CMToonCommon.hlsl"

            struct CMToonOutlineVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  ink        : TEXCOORD1;
                half   outer      : TEXCOORD2;
                nointerpolation float owner : TEXCOORD3;
            };

            CMToonOutlineVaryings CMToonOutlineVertex(CMToonAttributes input)
            {
                CMToonOutlineVaryings output;
                output.owner = input.outlineOS.w;
                output.outer = 1.0h;
                if (_HullMask < 0.5h) output.positionCS = CMToonPositionCS(input);   // the surface itself
                else if (_LineInside.a > 0.5h) output.positionCS = CMToonFighterLineCS(input, output.outer);
                else output.positionCS = CMToonOutlinePositionCS(input);
                output.positionWS = CMToonWorldPos(input);
                if (_Finish.y > 0.0h && input.outlineW.y > 19.5) output.positionWS.y *= 0.30;   // the heavy rock's line is as clear of the haze as the rock
                output.ink = _OutlineColor.rgb;
                if (_Finish.w > 0.0h && _ColorMode > 0.5)   // world finish 6: scenery lines in a dark version of their own colour
                {
                    half3 albedo;
                    half selfLit;
                    CMToonVertexColour(input.color, albedo, selfLit);
                    output.ink = CMOwnLine(_OutlineColor.rgb, albedo, _Finish.w);
                }
                return output;
            }

            half4 CMToonOutlineFragment(CMToonOutlineVaryings input) : SV_Target
            {
                CMToonFade(input.positionWS, _HullMask < 0.5h ? 0.0 : 3.0, input.owner);
                half ghost;
                CMToonGhost(input.positionWS, input.owner, ghost);
                if (CMToonGhostCut(ghost)) discard;
                if (_Ghost > 2.5h && _Ghost < 3.5h) clip(0.004h - ghost);   // no line on see-through stone
                bool grown = _Ghost > 5.5h && _Ghost < 6.5h;
                if (_Ghost > 4.5h && !grown && _HullMask > 0.5h) clip(0.3h - ghost);   // a kaiju's line goes first: with the lens in it one would look at the hull's dark inside
                if (grown && _HullMask > 0.5h) clip(length(input.positionWS - _WorldSpaceCameraPos) - 1.8);   // the grown one's stays in its window too, only not right at the lens
                if (_Ghost > 3.5h && _Ghost < 4.5h && input.outer < 0.5h) clip(0.5h - ghost);   // the egg keeps its outer line, so that one still sees where it is
                if (_Finish.w > 0.0h) return half4(CMToonFog(input.ink, input.positionWS), 1.0);   // far rocks fade, line and all
                if (_LineInside.a > 0.5h && input.outer < 0.5h) return half4(_LineInside.rgb, 1.0);   // inside the body: dark, never the team's colour
                return _OutlineColor;
            }
            ENDHLSL
        }

        // Pass 2: shadow casting. URP's ShadowCasterPass.hlsl supplies _LightDirection / _LightPosition and the bias
        // helpers; the vertex is our own so the shadow is cast from the same swayed position as the lit pass (URP's
        // ShadowPassVertex reads the undisplaced POSITION and the shadow would stay still under a bending bush).
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CMToonShadowVertex
            #pragma fragment CMToonShadowFragment

            // Point and spot light shadows use _LightPosition instead of _LightDirection.
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "CMToonCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"

            struct CMToonShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            CMToonShadowVaryings CMToonShadowVertex(CMToonAttributes input)
            {
                CMToonShadowVaryings output;
                float3 positionWS = CMToonWorldPos(input);
                float3 normalWS = TransformObjectToWorldNormal(CMToonSmoothNormalOS(input));
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 CMToonShadowFragment(CMToonShadowVaryings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // Pass 3: depth prepass / _CameraDepthTexture (2026-11-12): without it the object vanishes from depth-based
        // effects (SSAO, occluder dithering that reads depth, soft particles) whenever URP runs a prepass.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_GhostCull]
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CMToonDepthVertex
            #pragma fragment CMToonDepthFragment

            #include "CMToonCommon.hlsl"

            struct CMToonDepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                nointerpolation float owner : TEXCOORD1;
            };

            CMToonDepthVaryings CMToonDepthVertex(CMToonAttributes input)
            {
                CMToonDepthVaryings output;
                output.owner = input.outlineOS.w;
                output.positionCS = CMToonPositionCS(input);
                output.positionWS = CMToonWorldPos(input);
                return output;
            }

            half CMToonDepthFragment(CMToonDepthVaryings input) : SV_Target
            {
                CMToonFadeClip(input.positionWS, input.positionCS, input.owner);   // the depth prepass must leave the same holes
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // Pass 4: depth + world normals for SSAO and other normals-texture effects (2026-11-12).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_GhostCull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CMToonDepthNormalsVertex
            #pragma fragment CMToonDepthNormalsFragment

            #include "CMToonCommon.hlsl"

            struct CMToonDepthNormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                nointerpolation float owner : TEXCOORD2;
            };

            CMToonDepthNormalsVaryings CMToonDepthNormalsVertex(CMToonAttributes input)
            {
                CMToonDepthNormalsVaryings output;
                output.owner = input.outlineOS.w;
                output.positionCS = CMToonPositionCS(input);
                output.positionWS = CMToonWorldPos(input);
                output.normalWS = TransformObjectToWorldNormal(CMToonSmoothNormalOS(input));
                return output;
            }

            half4 CMToonDepthNormalsFragment(CMToonDepthNormalsVaryings input) : SV_Target
            {
                CMToonFadeClip(input.positionWS, input.positionCS, input.owner);
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
