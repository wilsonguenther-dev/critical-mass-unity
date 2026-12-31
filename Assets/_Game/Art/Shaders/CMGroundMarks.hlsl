// Marks laid over the painted ground (World finish; GroundMarks.cs bakes the map): water.
// Kept free of engine calls (only VNoise and Hex from the caller), like CMWorldGroundPaint.hlsl, so preview.sh can draw it.
#ifndef CM_GROUND_MARKS_INCLUDED
#define CM_GROUND_MARKS_INCLUDED

// shore: 0.5 on the waterline, rising to 1 half a unit in, falling to 0 half a unit out. Damp earth, then shallow water the ground
// shows through, then deep water; two slow crossing waves leave soft light lines. No border line anywhere.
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
