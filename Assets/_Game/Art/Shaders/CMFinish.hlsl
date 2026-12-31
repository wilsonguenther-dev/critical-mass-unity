// World finish, step 6: worn edges, grass over the cliff lip, streaky water with foam, quiet clouds and softer lines, all inside the
// one toon shader. _Finish (0 on every material but the scenery's own copies, WorldFinish.Dress) says what a material takes:
// x worn edges, y cliff look, z 1 water / 2 clouds in the deep, w how much the line takes the surface's own colour.
// Colours go in BEFORE the light bands, so night, shadows and fog treat them like any other paint.
#ifndef CM_FINISH_INCLUDED
#define CM_FINISH_INCLUDED

/// The paint sheet from the side a face looks to most (r strokes, g leaf dabs, b running water), "tile" u to a repeat.
half3 CMSheet(float3 p, float3 n, float3 dpx, float3 dpy, float tile)
{
    float3 a = abs(n);
    float2 uv, dx, dy;
    if (a.y > max(a.x, a.z)) { uv = p.xz; dx = dpx.xz; dy = dpy.xz; }
    else if (a.x > a.z) { uv = p.zy; dx = dpx.zy; dy = dpy.zy; }
    else { uv = p.xy; dx = dpx.xy; dy = dpy.xy; }
    return SAMPLE_TEXTURE2D_GRAD(_CMGrainTex, sampler_CMGrainTex, uv / tile, dx / tile, dy / tile).rgb;
}

/// Worn edges: the bevels of stone and wood catch paler, scuffed paint. uv.x is 9 on a bevel (WornEdges.cs), an ordinary 0..1
/// texture place anywhere else. grain is the CMGrain multiplier (1 without the sheet).
half3 CMWornEdge(half3 c, float2 uv, half grain, half amount)
{
    half w = (half)saturate(uv.x - 8.0) * amount * saturate(0.65h + (grain - 1.0h) * 1.6h);
    return lerp(c, c * 1.30h + half3(0.030h, 0.028h, 0.022h), w);
}

/// The island's sides: soft darker rock layers, grass hanging ragged over the lip, paler and cooler with depth.
/// depth: u below the ground's edge (IslandSkirt, UV4.y).
half3 CMCliff(half3 c, float3 p, float3 n, float3 dpx, float3 dpy, float depth)
{
    half3 d = CMSheet(p, n, dpx, dpy, 2.6);
    float slow = sin(p.x * 0.83 + sin(p.z * 0.61) * 1.7) * 0.5 + 0.5;
    c *= 1.0h - 0.26h * (half)smoothstep(-0.2, 0.0, sin(depth * 7.5 + slow * 4.0 + d.r * 2.0)) * (half)saturate((depth - 0.3) * 4.0);
    float hang = 0.52 * d.g + 0.26 * slow - 0.06;
    half3 grass = lerp(half3(0.159h, 0.332h, 0.054h), half3(0.238h, 0.451h, 0.068h), smoothstep(0.45h, 0.55h, d.g));
    c = lerp(c, grass, (half)smoothstep(-0.02, 0.02, hang - depth) * (half)step(0.0, 0.6 - abs(n.y)));
    return lerp(c, half3(0.275h, 0.456h, 0.604h), (half)saturate((depth - 0.5) / 6.0) * 0.55h);
}

/// Falling water: long pale streaks running down, and foam that churns at the foot. up: 0 at the foot .. 1 at the top of the fall.
half3 CMFallingWater(float3 p, float up, float time)
{
    half f = SAMPLE_TEXTURE2D(_CMGrainTex, sampler_CMGrainTex, float2((p.x + p.z) * 0.22, p.y * 0.09 + time * 0.16)).b;
    half3 c = lerp(half3(0.109h, 0.479h, 0.791h), half3(0.381h, 0.723h, 0.913h), smoothstep(0.47h, 0.53h, f));
    c = lerp(c, half3(0.888h, 0.965h, 1.0h), smoothstep(0.64h, 0.70h, f));
    half foam = 1.0h - (half)smoothstep(0.12, 0.26, up + f * 0.12);
    return lerp(c, lerp(half3(0.672h, 0.847h, 0.939h), half3(0.956h, 0.991h, 1.0h), smoothstep(0.40h, 0.44h, f)), foam);
}

/// The sea of cloud far below: wide soft patches in place of one flat colour. c the fogged colour, so it follows the time of day.
half3 CMQuietClouds(half3 c, float3 p)
{
    float2 q = p.xz * 0.075;
    float a = sin(q.x * 1.3 + sin(q.y * 0.9) * 1.9) + sin(q.y * 1.7 + sin(q.x * 1.1 + 2.0) * 1.6) + 0.5 * sin((q.x + q.y) * 3.1 + sin(q.x * 2.3) * 1.3);
    half deep = (half)smoothstep(-0.4, 1.6, a), pale = (half)smoothstep(0.3, 1.9, -a);
    return lerp(c * lerp(1.0h, half3(0.80h, 0.89h, 0.96h), deep * 0.6h), min(1.0h, c * 1.08h), pale * 0.7h);
}

/// The line round scenery: a dark version of its own colour instead of full navy, so fighters keep the strongest line.
half3 CMOwnLine(half3 navy, half3 albedo, half amount)
{
    return lerp(navy, lerp(albedo * half3(0.13h, 0.13h, 0.16h), navy, 0.45h), amount);
}

#endif
