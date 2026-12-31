// The paint grain of stone, wood and cliff (world finish, step 3): one grey sheet of brush strokes and cracks laid over the flat
// colours of the scenery, from the side each face looks to most. The sheet (red channel, tools/art/world_finish/paint.py) averages
// 0.5 = unchanged, and its mipmaps fade to that, so far scenery stays as calm and as bright as before. One texture read.
// Kept free of engine calls (only SAMPLE_TEXTURE2D_GRAD), so the preview tools can compile it too.
#ifndef CM_GRAIN_INCLUDED
#define CM_GRAIN_INCLUDED

#define CM_GRAIN_TILE_U 4.0   // the sheet covers 4 x 4 u

/// The multiplier for the colour: 1 +- amount. p the unswayed world position, n the world normal, dpx dpy the screen steps of p
/// (taken outside, so the seam between two faces picks the right mipmap).
half CMGrain(float3 p, float3 n, float3 dpx, float3 dpy, half amount)
{
    float3 a = abs(n);
    float2 uv, dx, dy;
    if (a.y > max(a.x, a.z)) { uv = p.xz; dx = dpx.xz; dy = dpy.xz; }
    else if (a.x > a.z) { uv = p.zy; dx = dpx.zy; dy = dpy.zy; }
    else { uv = p.xy; dx = dpx.xy; dy = dpy.xy; }
    half g = SAMPLE_TEXTURE2D_GRAD(_CMGrainTex, sampler_CMGrainTex, uv / CM_GRAIN_TILE_U, dx / CM_GRAIN_TILE_U, dy / CM_GRAIN_TILE_U).r;
    return 1.0h + (g - 0.5h) * 2.0h * amount;
}

#endif
