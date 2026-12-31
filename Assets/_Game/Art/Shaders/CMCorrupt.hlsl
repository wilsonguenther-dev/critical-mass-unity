// The corruption on the ground (World finish; SpoiltGround.cs sets the two values once a frame, both 0 = nothing changes).
//   _CMSpoilt : the corruption island. xy = its middle (world x, z), z = how far it reaches (u), w = strength 0..1
//   _CMStain  : the stain round the egg. xy, z, w the same; it grows with the corruption number of the match
// Kept free of engine calls, so preview.sh can draw it on a plain Mac.
#ifndef CM_CORRUPT_INCLUDED
#define CM_CORRUPT_INCLUDED

float4 _CMSpoilt;
float4 _CMStain;

// The two shares at a place. The edge of the stain runs out in tongues, the same ones on the ground and on the shrine's paving.
half CMSpoiltShare(float2 at)
{
    return (half)(_CMSpoilt.w * (1.0 - smoothstep(_CMSpoilt.z - 2.0, _CMSpoilt.z, length(at - _CMSpoilt.xy))));
}

half CMStainShare(float2 at)
{
    float2 d = at - _CMStain.xy;
    if (_CMStain.w <= 0.0 || dot(d, d) > _CMStain.z * _CMStain.z * 1.75) return 0.0h;   // far from the egg, or no corruption yet
    float r = length(d), a = atan2(d.y, d.x);
    float tongue = 1.0 + 0.16 * sin(a * 5.0 + 1.0) + 0.10 * sin(a * 11.0 + 2.0) + 0.06 * sin(a * 23.0 + r);
    return (half)(_CMStain.w * (1.0 - smoothstep(0.82, 1.0, r / max(0.01, _CMStain.z * tongue))));
}

// Scenery on the corruption island: whatever is green is dead, the rest loses half its colour.
half3 CMSpoiltScenery(half3 c, half share)
{
    half light = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    half green = saturate((c.g - max(c.r * 0.92h, c.b)) * 9.0h);
    half3 dead = light * half3(0.92h, 0.70h, 0.86h);
    half3 dull = lerp(c, light * half3(0.92h, 0.86h, 0.98h), 0.5h);
    return lerp(c, lerp(dull, dead, green), share);
}

// The shrine's own stone inside the stain.
half3 CMStainedStone(half3 c, half share)
{
    half light = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    return lerp(c, light * half3(0.46h, 0.24h, 0.76h) + half3(0.024h, 0.007h, 0.055h), share * 0.85h);
}

#endif
