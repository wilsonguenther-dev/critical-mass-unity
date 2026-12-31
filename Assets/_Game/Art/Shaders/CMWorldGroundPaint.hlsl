// CM/WorldGround, painted (world finish, step 2): the island ground from repeating paint tiles instead of cell patterns worked out
// per pixel. The tiles (tools/art/world_finish/paint.py) hold how much lighter or darker the paint makes the flat ground colour,
// 0.5 = unchanged, so the average ground colour stays with the colours below and the day grade.
//
// Cost per pixel: 5 tile reads, 2 field reads, 3 value noises. The unpainted ground works out up to three Voronoi patterns (34
// hashed cells each), 8 value noises and 3 or 4 field reads.
//
// Field channels in this mode (WorldField.Paint): R path distance, G tone (+1 a light grass patch, -1 a dark or mossy one), B dirt
// (sites, dirt patches and wheel ruts), A shade where things meet the ground.
//
// Kept free of engine calls (only SAMPLE_TEXTURE2D*, Hash21, VNoise, Field, Hex from the caller), so
// tools/art/world_finish/preview.sh can compile this very file on a plain Mac and draw the ground with it.
#ifndef CM_WORLD_GROUND_PAINT_INCLUDED
#define CM_WORLD_GROUND_PAINT_INCLUDED

#define CM_TILE_U 8.0          // one tile covers 8 x 8 u
#define CM_TILE_TURN 0.70710678 // tiles lie turned on the diagonal, so grass grows up the screen of the match camera (Unity yaw 225)
#include "CMStoneCentres.hlsl"
#define CM_CALM 0.28          // how much quieter the paving's own edges are where it is laid solid: the hill, the base yards, the bridge ends

struct CMGroundPaint
{
    half3 flatColor;   // before the day grade
    half3 paint;       // multiplier after it
};

CMGroundPaint CMPaintGround(float2 sim)
{
    float2 t = float2(-sim.x - sim.y, sim.x - sim.y) * CM_TILE_TURN;   // x to the right of the screen, y down it
    float2 uv = float2(t.x, -t.y) / CM_TILE_U;   // picture rows run down
    half4 grassT = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, uv);
    half4 stoneT = SAMPLE_TEXTURE2D(_StoneTex, sampler_StoneTex, uv);
    half3 dirtT = SAMPLE_TEXTURE2D(_DirtTex, sampler_DirtTex, uv).rgb;
    int stoneNo = (int)(SAMPLE_TEXTURE2D_LOD(_StoneIdTex, sampler_StoneIdTex, uv, 0).r * 255.0 + 0.5);
    half blade = grassT.a;

    float broad = VNoise(sim * 0.16 + float2(3.0, 9.0));
    float mid = VNoise(sim * 0.45 + float2(13.0, 5.0));
    float4 F = Field(sim + float2(mid - 0.5, broad - 0.5) * 1.2);

    // Grass: two greens in broad soft patches, then the light and the dark patches of the layout with a leafy edge.
    half3 col = lerp(Hex(0x9B, 0xB8, 0x4B), Hex(0xAC, 0xCB, 0x56), saturate(broad * 1.3 - 0.15 + (mid - 0.5) * 0.5));
    half tone = (half)F.g + (blade - 0.45h) * 0.35h * step(0.02, abs(F.g));
    col = lerp(col, Hex(0xBD, 0xD6, 0x5C), 0.55h * saturate(tone));
    col = lerp(col, Hex(0x7F, 0xA6, 0x45), 0.5h * saturate(-tone));
    half3 paint = grassT.rgb;

    // Dirt grows in between the blades.
    half edgeOfDirt = step(0.02, F.b) * step(F.b, 0.98);
    half dirt = smoothstep(0.38, 0.62, F.b + (0.5 - blade) * 0.55 * edgeOfDirt);
    col = lerp(col, Hex(0xCC, 0x9A, 0x64), dirt);
    paint = lerp(paint, dirtT, dirt);

    // Paving: a stone is laid or not as a whole, by the path distance at its own centre; loose ones run out into the grass.
    // The centre comes from a table, not from the pixel, so every pixel of a stone agrees.
    float2 own = CM_STONE_CENTRES[stoneNo];
    float2 tile = floor((t - own) / CM_TILE_U + 0.5);
    float2 c = own + tile * CM_TILE_U;
    float2 centre = float2(c.y - c.x, -c.x - c.y) * CM_TILE_TURN;
    float path = Field(centre).r;
    float width = 2.25 + 0.7 * VNoise(centre * 0.18);
    float h = Hash21(float2(tile.x * 64.0 + stoneNo + 7.0, tile.y + 31.0));
    float laid = max(step(path, width) * step(0.02, h), step(path, width + 1.5) * step(0.84, h));
    float joint = smoothstep(0.02, 0.09, stoneT.a * 0.5 + (0.45 - blade) * 0.10);
    half stone = (half)(laid * max(joint, step(path, width - 0.75)));   // grass closes the joints only at the edge of the path
    float pick = frac(h * 7.31);
    half3 slab = pick < 0.33 ? Hex(0xE0, 0xC2, 0x98) : (pick < 0.67 ? Hex(0xD5, 0xBA, 0x92) : Hex(0xDE, 0xCB, 0xA8));
    // Where it is laid solid people fight on it: its joints, light rims and odd stones step back, so the fighters stand out.
    half calm = (half)(CM_CALM * laid * (1.0 - smoothstep(width - 0.4, width + 0.4, path)));
    slab = lerp(slab, Hex(0xD9, 0xC2, 0x9A), calm * 1.6h);
    stone = max(stone, calm * 1.3h);
    col = lerp(col, slab, stone);
    half3 stonePaint = lerp(stoneT.rgb, half3(0.47h, 0.47h, 0.47h), calm);
    paint = lerp(paint, stonePaint, stone);

    CMGroundPaint o;
    o.flatColor = col;
    o.paint = paint * 2.0h;
    return o;
}

#endif
