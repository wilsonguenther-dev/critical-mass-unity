// Marks laid over the painted ground (World finish; GroundMarks.cs bakes the map): water.
// and corrupted ground.
// Kept free of engine calls (only VNoise and Hex from the caller), like CMWorldGroundPaint.hlsl, so preview.sh can draw it.
#ifndef CM_GROUND_MARKS_INCLUDED
#define CM_GROUND_MARKS_INCLUDED

// shore: 0.5 on the waterline, rising to 1 half a unit in, falling to 0 half a unit out. Damp earth, then shallow water the ground
// shows through, then deep water; two slow crossing waves leave soft light lines. No border line anywhere.
// Roots that crawl out from a middle: d = how far from it (u), reach = how far they go. Nine thick ones, and between them thinner ones that
// start further out. x = how near the middle line of a root, in root widths (0 on it), y = the same for the light beside it.
half2 CMRoots(float2 sim, float2 d, float reach)
{
    float r = length(d), turn = atan2(d.y, d.x) / 6.2831853, wander = (VNoise(sim * 0.42 + 7.0) - 0.5) * 0.95 + (VNoise(sim * 1.3 + 19.0) - 0.5) * 0.30;
    float out01 = saturate(r / max(0.01, reach));
    float a = abs(frac(turn * 9.0 + wander) - 0.5) * 6.2831853 * r / 9.0, b = abs(frac(turn * 22.0 + wander * 2.0 + 0.3) - 0.5) * 6.2831853 * r / 22.0;
    float wa = 0.20 * (1.0 - out01) + 0.05, wb = 0.11 * (1.0 - out01 * 0.7) * smoothstep(0.2, 0.4, out01) + 0.001;
    float k = min(a / wa, b / wb);
    return half2((half)(1.0 - smoothstep(0.7, 1.15, k)), (half)(1.0 - smoothstep(0.6, 4.0, a / wa)));
}

// The corruption island (spoilt) and the stain round the egg (stain): dead grass and dull stone, black roots with a slow purple light
// along them; the stain is purple through and through. Never red or cyan, those are the teams.
half3 CMCorruptGround(half3 col, float2 sim, half spoilt, half stain, float time, half polish)
{
    half light = dot(col, half3(0.2126h, 0.7152h, 0.0722h));
    half green = saturate((col.g - max(col.r, col.b)) * 9.0h);
    half3 dead = lerp(lerp(col, light * half3(0.80h, 0.72h, 0.90h), 0.65h), light * half3(0.84h, 0.66h, 0.68h), green);
    col = lerp(col, dead, spoilt);
    half3 fill = light * half3(0.46h, 0.24h, 0.76h) + half3(0.024h, 0.007h, 0.055h);
    // Second polish: the stain's ground is a dull grey violet, and its thin veins carry the colour.
    [branch] if (polish > 0.5h) fill = light * half3(0.53h, 0.43h, 0.64h) + half3(0.012h, 0.008h, 0.022h);
    col = lerp(col, fill, stain * 0.85h);
    float2 at = float2(sim.x, -sim.y);
    half2 root = CMRoots(sim, at - (stain > spoilt ? _CMStain.xy : _CMSpoilt.xy), stain > spoilt ? _CMStain.z : _CMSpoilt.z) * max(spoilt, stain);
    half pulse = (half)(0.75 + 0.25 * sin(time * 0.9 + length(at - _CMSpoilt.xy) * 0.6));
    col += Hex(0x8E, 0x3F, 0xD1) * (root.y * pulse * (0.40h + 0.30h * stain * step(0.5h, polish)));
    return lerp(col, Hex(0x2C, 0x22, 0x36), root.x * 0.85h);
}

half3 CMPool(half3 col, float2 sim, half shore, float time)
{
    float w = shore + (VNoise(sim * 2.6 + 5.0) - 0.5) * 0.12;
    col *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.66h, 0.64h, 0.62h), (half)smoothstep(0.14, 0.46, w));
    half inside = (half)smoothstep(0.47, 0.56, w), deep = (half)smoothstep(0.54, 0.92, w);
    half3 water = lerp(col * 0.35h + Hex(0x6E, 0xA9, 0xA6) * 0.62h, Hex(0x2F, 0x70, 0x90), deep);
    float wave = VNoise(sim * 2.1 + float2(time * 0.22, time * 0.10)) + VNoise(sim * 2.9 + float2(-time * 0.13, time * 0.19) + 17.0);
    half glint = (half)(1.0 - smoothstep(0.0, 0.16, abs(wave - 1.0)));
    water += Hex(0x9C, 0xCB, 0xD0) * (glint * (0.06h + 0.11h * deep));
    return lerp(col, water, inside);
}

#endif
