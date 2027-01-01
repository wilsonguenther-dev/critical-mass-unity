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

float CMCloudHash(float2 p)
{
    float3 a = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    a += dot(a, a.yzx + 33.33);
    return frac((a.x + a.y) * a.z);
}

/// Rock and masonry in the way of the walls (world polish 1): rough courses of blocks with a dark joint and a pale worn upper edge, each
/// its own shade. down: u from the top, wobbled by the caller. Arithmetic only. px: the size of a pixel on the surface, u; tall: a course.
half3 CMRockBlocks(half3 c, float3 p, float3 n, float px, float down, float tall)
{
    float wide = tall * 1.9, v = down / tall, row = floor(v), along = abs(n.x) > abs(n.z) ? p.z : p.x;
    float u = along / wide + 0.37 * row + CMCloudHash(float2(row, 5.0)), cell = floor(u);
    float under = (v - row) * tall, over = tall - under, side = (u - cell) * wide;
    side = min(side, wide - side);
    float w = 0.030 + 0.6 * px, bed = min(under, over);
    half h = (half)CMCloudHash(float2(cell, row + 11.0));
    half dark = (half)max(smoothstep(w * 1.4, w * 0.5, bed), 0.65 * smoothstep(w * 1.4, w * 0.5, side)), lip = (half)(smoothstep(w * 1.2, w * 1.8, under) * smoothstep(0.17 + w, 0.10 + w, under));
    return c * (0.90h + 0.20h * h) * (1.0h + 0.34h * lip) * (1.0h - 0.46h * dark);
}

half3 CMCliffPainted(half3 c, float3 p, float3 n, float3 dpx, float3 dpy, float depth)
{
    half deep = (half)step(19.5, depth);   // IslandSkirt.PaintedRock, the heavy rock of the second polish: the same courses, larger and rougher, and moss ledges of its own
    depth -= 20.0 * deep;
    half3 d = CMSheet(p, n, dpx, dpy, 2.6);
    float slow = sin(p.x * 0.83 + sin(p.z * 0.61) * 1.7) * 0.5 + 0.5;
    c = lerp(c, CMRockBlocks(c, p, n, length(dpx) + length(dpy), depth + lerp(0.22, 0.75, deep) * slow + lerp(0.10, 0.30, deep) * d.r, lerp(0.56, 1.25, deep)), (half)saturate((depth - 0.35) * 5.0) * (half)step(c.g, c.r * 1.12h) * (1.0h - 0.35h * deep));   // the moss ledge stays moss
    float hang = 0.52 * d.g + 0.26 * slow - 0.06;
    half3 grass = lerp(half3(0.159h, 0.332h, 0.054h), half3(0.238h, 0.451h, 0.068h), smoothstep(0.45h, 0.55h, d.g));
    c = lerp(c, grass, (half)smoothstep(-0.02, 0.02, hang - depth) * (half)step(0.0, 0.6 - abs(n.y)));
    // Moss lies along a ledge near every 2.4 u, in stretches, ragged below.
    float at = (depth - 1.10 - 0.75 * slow) / 2.4, below = (at - floor(at)) * 2.4, stretch = sin(p.x * 0.47 + floor(at) * 2.1) + sin(p.z * 0.58 - floor(at) * 1.3);
    half moss = deep * (half)(step(0.0, at) * smoothstep(-0.02, 0.02, 0.16 + 0.75 * d.g + 0.20 * slow - below) * smoothstep(-0.25, 0.05, stretch));
    c = lerp(c, grass * (0.92h - 0.05h * (half)min(depth, 8.0)), moss);
    // The old rings pale into the sky; the heavy rock goes dark and cool, so the drop reads.
    return lerp(c, lerp(half3(0.275h, 0.456h, 0.604h), half3(0.016h, 0.024h, 0.044h), deep), (half)saturate((depth - lerp(0.5, 1.0, deep)) / lerp(6.0, 7.0, deep)) * 0.55h);
}

/// The island's sides: rough courses of rock blocks, grass hanging ragged over the lip, paler and cooler with depth.
/// depth: u below the ground's edge (IslandSkirt, UV4.y).
half3 CMCliff(half3 c, float3 p, float3 n, float3 dpx, float3 dpy, float depth)
{
    half3 o = c;   // one way out of the function: the compiler warns of an early return in a branch
    [branch] if (depth > 39.5) o = lerp(c, half3(0.016h, 0.024h, 0.044h), (half)saturate((depth - 41.0) / 7.0) * 0.55h);   // IslandSkirt.PlainRock (Low): plain facets, nothing read
    else o = CMCliffPainted(c, p, n, dpx, dpy, depth);
    return o;
}

/// Falling water: long pale streaks running down, and foam that churns at the foot. up: 0 at the foot .. 1 at the top of the fall.
half3 CMFallingWater(float3 p, float up, float time, float3 dpx, float3 dpy)
{
    half f = SAMPLE_TEXTURE2D_GRAD(_CMGrainTex, sampler_CMGrainTex, float2((p.x + p.z) * 0.22, p.y * 0.09 + time * 0.16), float2((dpx.x + dpx.z) * 0.22, dpx.y * 0.09), float2((dpy.x + dpy.z) * 0.22, dpy.y * 0.09)).b;
    half3 c = lerp(half3(0.109h, 0.479h, 0.791h), half3(0.381h, 0.723h, 0.913h), smoothstep(0.47h, 0.53h, f));
    c = lerp(c, half3(0.888h, 0.965h, 1.0h), smoothstep(0.64h, 0.70h, f));
    half foam = 1.0h - (half)smoothstep(0.12, 0.26, up + f * 0.12);
    return lerp(c, lerp(half3(0.672h, 0.847h, 0.939h), half3(0.956h, 0.991h, 1.0h), smoothstep(0.40h, 0.44h, f)), foam);
}

float CMCloudNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    return lerp(lerp(CMCloudHash(i), CMCloudHash(i + float2(1, 0)), f.x), lerp(CMCloudHash(i + float2(0, 1)), CMCloudHash(i + float2(1, 1)), f.x), f.y);
}

/// The sea of cloud far below, painted on its flat floor: soft-edged clouds, lit from one side, with blue between them. The blue is the
/// drop. (The 130 modelled puffs had hard white edges; WorldView leaves them out.) c the fogged colour, so it follows the time of day.
half3 CMQuietClouds(half3 c, float3 p)
{
    float2 q = p.xz * 0.085;
    q += 0.22 * sin(q.yx * 2.3 + float2(0.7, 2.1));
    float low = CMCloudNoise(q) * 0.56 + CMCloudNoise(q * 2.1 + float2(7, 3)) * 0.29, d = low + CMCloudNoise(q * 4.6 + float2(1, 9)) * 0.15;
    float2 l = q - float2(0.16, 0.10);
    float toLight = CMCloudNoise(l) * 0.56 + CMCloudNoise(l * 2.1 + float2(7, 3)) * 0.29;
    half cover = (half)smoothstep(0.44, 0.68, d) * 0.78h, lit = (half)saturate((low - toLight) * 2.6 + 0.5);
    half3 pale = min(1.0h, (c * 0.45h + dot(c, half3(0.2126h, 0.7152h, 0.0722h)) * 0.62h) * (0.97h + 0.20h * lit));
    return lerp(c * half3(0.74h, 0.86h, 0.95h), pale, cover);
}

/// The line round scenery: a dark version of its own colour instead of full navy, so fighters keep the strongest line.
half3 CMOwnLine(half3 navy, half3 albedo, half amount)
{
    return lerp(navy, lerp(albedo * half3(0.13h, 0.13h, 0.16h), navy, 0.45h), amount);
}

#endif
