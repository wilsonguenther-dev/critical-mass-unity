// CM/WorldGround, painted (world finish, step 2): the island ground from repeating paint tiles instead of cell patterns worked out
// per pixel. The tiles (tools/art/world_finish/paint.py) hold how much lighter or darker the paint makes the flat ground colour,
// 0.5 = unchanged, so the average ground colour stays with the colours below and the day grade.
//
// Cost per pixel: 5 tile reads, 2 field reads, 4 value noises (one more with the second polish). The unpainted ground works out up to three Voronoi patterns (34
// hashed cells each), 8 value noises and 3 or 4 field reads.
//
// Field channels in this mode (WorldField.Paint): R path distance, G tone (+1 a light grass patch, -1 a dark or mossy one), B dirt
// (sites, dirt patches and wheel ruts), A shade where things meet the ground.
//
// Kept free of engine calls (only SAMPLE_TEXTURE2D*, Hash21, VNoise, Field, CMPixel, Hex from the caller), so
// tools/art/world_finish/preview.sh can compile this very file on a plain Mac and draw the ground with it.
#ifndef CM_WORLD_GROUND_PAINT_INCLUDED
#define CM_WORLD_GROUND_PAINT_INCLUDED

#define CM_TILE_U 8.0          // one tile covers 8 x 8 u
#define CM_TILE_TURN 0.70710678 // tiles lie turned on the diagonal, so grass grows up the screen of the match camera (Unity yaw 225)
#include "CMStoneCentres.hlsl"
#define CM_SICK float3(56.0, 64.0, 11.5)   // second polish: the corruption island, middle and reach, sim x and z
#define CM_HILL_RING 8.88      // second polish: where the lane round the hill begins, u from its middle
#define CM_LANE 1.35          // second polish: half the width of a lane, u
#define CM_KERB 0.36          // second polish: how far beyond that its outermost stones may reach
#define CM_HILL_FOOT 5.0      // second polish: this far out from there the hill's walls stand: laid stone to their feet, no bare earth
#define CM_CALM 0.28          // how much quieter the paving's own edges are where it is laid solid: the hill, the base yards, the bridge ends

struct CMGroundPaint
{
    half3 flatColor;   // before the day grade
    half3 paint;       // multiplier after it
    half blade, earth; // the height of the grass here; 1 on grass and soil, 0 on a stone (CMBattleMarks.hlsl)
    half3 soil;        // the earth under it, as paint
};

// Second polish of the world (WorldPolish2.cs, _Polish2): all of it works on the paint, after the day grade, which would wash the
// colours out again. One more value noise and no more tile reads than before.
//
// Meadow: a clear-edged light and a deep patch cut along the blades, long grass away from the road, and small flowers in drifts.
void CMMeadow(float2 sim, float broad, float mid, float field, half blade, half path, inout half3 paint)
{
    half cut = (blade - 0.45h) * 0.30h;
    half sun = smoothstep(0.55h, 0.61h, (half)(field * 0.62 + mid * 0.38) + cut);
    half deep = smoothstep(0.60h, 0.66h, (half)(1.0 - field * 0.55 - broad * 0.45) + cut);
    half away = saturate((path - 2.2h) * 0.5h);
    paint *= lerp(half3(1.0h, 1.0h, 1.0h), half3(1.17h, 1.17h, 0.82h), sun);
    paint *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.62h, 0.82h, 0.78h), deep * (0.4h + 0.45h * away));
    // Flowers: at most one in a 0.34 u square, thick in the middle of a drift and thin at its rim, off the road; white, butter yellow or
    // pale blue-violet, each drift one colour.
    float2 q = sim / 0.34;
    float2 cell = floor(q);
    float h = Hash21(cell + float2(3.0, 71.0));
    half drift = (half)saturate((broad * 0.5 + field * 0.5 - 0.56) * 5.0) * away;
    [branch] if (h < drift * 0.38)
    {
        float2 at = q - cell - 0.5 - (float2(frac(h * 91.7), frac(h * 57.3)) - 0.5) * 0.62;
        half r = (half)length(at) / (0.75h + 0.55h * (half)frac(h * 23.9));
        half3 petal = field > 0.70 ? half3(1.21h, 1.00h, 0.42h) : (broad > 0.66 ? half3(0.98h, 0.86h, 1.45h) : half3(1.24h, 1.20h, 1.30h));
        paint = lerp(paint, paint * 0.62h, 1.0h - smoothstep(0.20h, 0.32h, r));
        paint = lerp(paint, petal, 1.0h - smoothstep(0.13h, 0.19h, r));
    }
}

// Old road: every stone has its own tone out of three families (honey, cream, blue-grey) that change along the road, darker and
// mossy beside the lane, pale and even in it.
void CMOldRoad(float2 centre, float h, float path, float width, float field, half blade, half calm, half here, half lane,
    inout half3 stonePaint, inout half3 paint)
{
    float region = VNoise(centre * 0.13 + float2(23.0, 2.0));
    float pick = frac(h * 13.7 + region * 1.6);
    half3 tint = pick < 0.40 ? half3(1.14h, 0.98h, 0.78h) : (pick < 0.72 ? half3(1.10h, 1.04h, 0.92h) : half3(0.80h, 0.87h, 0.93h));
    half value = 0.80h + 0.26h * (half)frac(h * 37.1);
    // The lane: pale, close in tone, hardly any moss.
    tint = lerp(tint, half3(1.17h, 1.12h, 1.02h), lane * 0.8h);
    value = lerp(value, 1.38h + 0.10h * (half)frac(h * 37.1), lane);
    stonePaint *= lerp(half3(1.0h, 1.0h, 1.0h), tint * value, 1.0h - calm);
    // Moss creeps over the slabs beside it, along the blades.
    half moss = saturate((half)(field * 1.5 - 0.62) + (blade - 0.5h) * 0.7h) * (1.0h - lane) * (1.0h - calm);
    stonePaint = lerp(stonePaint, half3(0.40h, 0.55h, 0.24h), saturate(moss) * 0.62h);
    // Earth shows between and beside the stones.
    half lip = 1.0h - smoothstep((half)width - 0.5h, (half)width + 0.45h, here);
    paint *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.70h, 0.68h, 0.62h), lip * (1.0h - calm * 1.5h));
}

// Which ground an island has: 0 road (laid stone), 1 yard (swept earth in a stone kerb), 2 cart track (two ruts, ferns), 3 garden (small cobbles).
int CMLook(float2 sim)
{
    float2 p = float2(min(sim.x, _FieldRect.z - sim.x), sim.y);
    float2 a = p - _P2Court.xy, b = p - _P2Garden.xy, c = p - _P2TrackN.xy, d = p - _P2TrackS.xy;
    return dot(a, a) < _P2Court.z * _P2Court.z ? 1 : dot(b, b) < _P2Garden.z * _P2Garden.z ? 3 : (dot(c, c) < _P2TrackN.z * _P2TrackN.z || dot(d, d) < _P2TrackS.z * _P2TrackS.z) ? 2 : 0;
}

// The middle of the stone a point lies in (sim), from the stone's number in the tile.
float2 CMStoneMiddle(float2 t, float fine, int no, inout float2 tile)
{
    float2 own = CM_STONE_CENTRES[no];
    tile = floor((t * fine - own) / CM_TILE_U + 0.5);
    float2 c = (own + tile * CM_TILE_U) / fine;
    return float2(c.y - c.x, -c.x - c.y) * CM_TILE_TURN;
}

CMGroundPaint CMPaintGround(float2 sim)
{
    float broad = VNoise(sim * 0.16 + float2(3.0, 9.0));
    float mid = VNoise(sim * 0.45 + float2(13.0, 5.0));
    float4 F = Field(sim + float2(mid - 0.5, broad - 0.5) * 1.2);
    // Second polish: the lane is a band of small pale cobbles in a dark kerb on every island, so the way to the hill can be followed;
    // what lies beside it belongs to the island.
    int look = _Polish2 > 0.5h ? CMLook(sim) : 0;
    // Round the hill the path map ends in steps, so the lane's inner side is a circle of its own.
    float ring = length(sim - _P2Fight.xy) - CM_HILL_RING;
    float2 t = float2(-sim.x - sim.y, sim.x - sim.y) * CM_TILE_TURN;   // x to the right of the screen, y down it
    float2 uv = float2(t.x, -t.y) / CM_TILE_U;   // picture rows run down
    half4 grassT = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, uv);
    // Cobbles are the same stones, about half as big. A cobble belongs to the lane or not as a whole (below, by its own middle), so the
    // lane ends in the round edges of stones, not in a ruled line; the strip they end in is CM_KERB wide.
    half strip = _Polish2 > 0.5h ? (half)(step(F.r, CM_LANE + CM_KERB) * step(-CM_KERB, ring)) : 0.0h;
    float fine = look == 3 || strip > 0.5h ? 1.9 : 1.0;
    int stoneNo = (int)(SAMPLE_TEXTURE2D_LOD(_StoneIdTex, sampler_StoneIdTex, uv * fine, 0).r * 255.0 + 0.5);
    float2 tile = float2(0.0, 0.0);
    float2 centre = CMStoneMiddle(t, fine, stoneNo, tile);
    float path = Field(centre).r;
    // Round the hill the lane's inner side is made of whole cobbles too, and what is no cobble of it is the big old slabs, not bare earth.
    [branch] if (strip > 0.5h && look != 3 && ring < CM_HILL_FOOT && (path > CM_LANE || length(centre - _P2Fight.xy) < CM_HILL_RING))
    {
        strip = 0.0h;
        fine = 1.0;
        stoneNo = (int)(SAMPLE_TEXTURE2D_LOD(_StoneIdTex, sampler_StoneIdTex, uv, 0).r * 255.0 + 0.5);
        centre = CMStoneMiddle(t, fine, stoneNo, tile);
        path = Field(centre).r;
    }
    float px = CMPixel(sim);
    half4 stoneT = SAMPLE_TEXTURE2D_BIAS(_StoneTex, sampler_StoneTex, uv * fine, -0.7 * _Polish2);   // the second polish reads the stones a little sharper
    half3 dirtT = SAMPLE_TEXTURE2D_BIAS(_DirtTex, sampler_DirtTex, uv, -0.9 * _Polish2).rgb;
    dirtT = lerp(dirtT, (dirtT - 0.5h) * 1.5h + 0.5h, _Polish2);   // and the earth beside them as crisp: its pebbles and cracks are painted fainter than the stones
    half blade = grassT.a;

    // Grass: two greens in broad soft patches, then the light and the dark patches of the layout with a leafy edge.
    half3 col = lerp(Hex(0x9B, 0xB8, 0x4B), Hex(0xAC, 0xCB, 0x56), saturate(broad * 1.3 - 0.15 + (mid - 0.5) * 0.5));
    half tone = (half)F.g + (blade - 0.45h) * 0.35h * step(0.02, abs(F.g));
    col = lerp(col, Hex(0xBD, 0xD6, 0x5C), 0.55h * saturate(tone));
    col = lerp(col, Hex(0x7F, 0xA6, 0x45), 0.5h * saturate(-tone));
    half3 paint = grassT.rgb;
    float field = VNoise(sim * 0.27 + float2(41.0, 17.0));   // only read by the second polish; the same noise shapes its meadows and its moss
    // No meadow on the corruption island: nothing blooms there.
    [branch] if (_Polish2 > 0.5h && dot(sim - CM_SICK.xy, sim - CM_SICK.xy) > CM_SICK.z * CM_SICK.z) CMMeadow(sim, broad, mid, field, blade, (half)F.r, paint);

    // Dirt grows in between the blades.
    half edgeOfDirt = step(0.02, F.b) * step(F.b, 0.98);
    half dirt = smoothstep(0.38, 0.62, F.b + (0.5 - blade) * 0.55 * edgeOfDirt);
    col = lerp(col, Hex(0xCC, 0x9A, 0x64), dirt);
    paint = lerp(paint, dirtT, dirt);

    // Paving: a stone is laid or not as a whole, by the path distance at its own centre; loose ones run out into the grass.
    // The centre comes from a table, not from the pixel, so every pixel of a stone agrees.
    half lane = strip * (half)step(path, CM_LANE), bare = look == 3 ? 0.0h : strip - lane;   // bare: the trodden earth between the last cobbles
    float width = 2.25 + 0.7 * VNoise(centre * 0.18);
    // Second polish: the old slabs beside the lane swell and pinch more, so more meadow shows between them.
    if (_Polish2 > 0.5h) width = 1.95 + 1.25 * VNoise(centre * 0.21 + float2(5.0, 11.0));
    // No lane runs through the gardens: a round walk of cobbles goes about the bed in the middle instead.
    [branch] if (look == 3) { path = abs(length(float2(min(centre.x, _FieldRect.z - centre.x), centre.y) - _P2Garden.xy) - 2.5); width = 0.62; }
    float h = Hash21(float2(tile.x * 64.0 + stoneNo + 7.0, tile.y + 31.0));
    float laid = max(step(path, width) * step(0.02, h), step(path, width + 1.5) * step(0.84, h));
    [branch] if (look == 1 || look == 2)
    {
        // A yard is swept earth inside a kerb of old slabs, a track has only worn shoulders and a few slabs of an older road.
        half way = (half)F.r + (half)(mid - 0.5) * 0.7h + (blade - 0.5h) * 0.45h;
        half reach = look == 1 ? (half)width + 0.2h : 2.15h;
        half earth = 1.0h - smoothstep(reach - 0.22h, reach + 0.05h, way);
        // The yard is raked in rings.
        half3 soil = look == 1 ? half3(1.44h, 1.36h, 1.14h) * (1.0h + 0.05h * (half)sin(F.r * 8.0 + mid * 3.0) + 0.12h * (half)(field - 0.5)) : half3(1.16h, 1.05h, 0.86h);
        col = lerp(col, Hex(0xD0, 0xB0, 0x82), earth);
        paint = lerp(paint, dirtT * soil, earth);
        laid = step(abs(path - (width + (look == 1 ? 0.15 : 0.75))), 0.42) * step(look == 1 ? 0.22 : 0.80, h);
    }
    laid = max(laid * (1.0 - lane - bare), lane);
    float joint = smoothstep(0.02, 0.09, stoneT.a * 0.5 + (0.45 - blade) * 0.10);
    half stone = (half)(laid * max(joint, step(path, width - 0.75)));   // grass closes the joints only at the edge of the path
    float pick = frac(h * 7.31);
    half3 slab = pick < 0.33 ? Hex(0xE0, 0xC2, 0x98) : (pick < 0.67 ? Hex(0xD5, 0xBA, 0x92) : Hex(0xDE, 0xCB, 0xA8));
    // Where it is laid solid people fight on it: its joints, light rims and odd stones step back, so the fighters stand out.
    half calm = (half)(CM_CALM * laid * (1.0 - smoothstep(width - 0.4, width + 0.4, path)));
    slab = lerp(slab, Hex(0xD9, 0xC2, 0x9A), calm * 1.6h);
    half fightHere = 0.0h;
    [branch] if (_Polish2 > 0.5h)
    {
        calm = max(calm * (1.0h - lane), lane * 0.12h);
        slab = lerp(slab, Hex(0xEE, 0xDF, 0xBE), lane);
        // Where people fight the stone has a third less colour and is a little darker (WorldPolish2.Fight).
        half fight = (half)(max(1.0 - smoothstep(_P2Fight.z - 2.5, _P2Fight.z, length(sim - _P2Fight.xy)), 1.0 - smoothstep(_P2FightEgg.z - 2.0, _P2FightEgg.z, length(sim - _P2FightEgg.xy))));
        fightHere = fight;
        half light = dot(slab, half3(0.2126h, 0.7152h, 0.0722h));
        slab = lerp(slab, lerp(half3(light, light, light), slab, 0.55h) * 0.66h, fight);
    }
    stone = max(stone, calm * 1.3h);
    // A stone is cut out by its number, read point by point from a small picture: near the camera the outline of one without a neighbour came
    // out as stairs. It fades over the last texel of its own soft height instead, before it gets there.
    half clean = 1.0h;
    [branch] if (_Polish2 > 0.5h)
    {
        clean = lerp(1.0h, (half)smoothstep(0.015, 0.060, stoneT.a), (half)lerp(smoothstep(width - 0.75, width - 0.25, path), smoothstep(CM_LANE - 0.45, CM_LANE - 0.25, path), (float)lane));
        stone *= clean;
    }
    [branch] if (bare > 0.5h)
    {
        half trod = 1.0h - smoothstep(CM_LANE - 0.1, CM_LANE + CM_KERB, F.r);   // darkest at the stones, then whatever lies beside the lane
        col = lerp(col, Hex(0xBC, 0x9A, 0x6E), trod);
        paint = lerp(paint, dirtT * 0.93h, trod);
        stone = 0.0h;
    }
    col = lerp(col, slab, stone);
    half3 stonePaint = lerp(stoneT.rgb, half3(0.47h, 0.47h, 0.47h), calm);
    [branch] if (_Polish2 > 0.5h) CMOldRoad(centre, h, path, width, field, blade, calm, (half)F.r, lane, stonePaint, paint);
    [branch] if (_Polish2 > 0.5h)
    {
        // The joint is a line of its own, about two pixels wide at any size of picture, thinner and fainter where people fight; the
        // stone's rim beside it catches a little light. stoneT.a rises by about 1.9 a u from the middle of a joint.
        half reach = (half)(px * 1.9 * fine);
        // An old slab in the earth or the grass has no neighbour to draw the other half of it, so its line is that much wider.
        half loose = (half)laid * lerp((half)smoothstep(width - 0.75, width - 0.25, path), (half)smoothstep(CM_LANE - 0.45, CM_LANE - 0.25, path) * 0.6h, lane), in2 = reach * 1.6h * loose;
        half joined = 1.0h - smoothstep(reach * 0.7h + in2, reach * 1.7h + in2, stoneT.a);
        half rim = smoothstep(reach * 1.5h + in2, reach * 2.2h + in2, stoneT.a) * (1.0h - smoothstep(reach * 3.0h + in2, reach * 4.5h + in2, stoneT.a));
        stonePaint *= (1.0h - joined * lerp(0.52h, 0.32h, fightHere)) * (1.0h + rim * lerp(0.08h, 0.03h, fightHere));
        stone = max(stone, joined * (half)laid * 0.85h * clean);
    }
    paint = lerp(paint, stonePaint, stone);
    // A soft kerb: the outermost cobbles are a touch paler; away from the hill, where old slabs begin, a seam that fades outwards.
    [branch] if (_Polish2 > 0.5h && look != 3)
        paint *= 1.0h + 0.08h * lane * (half)smoothstep(CM_LANE - 0.45, CM_LANE - 0.30, path)
            - 0.45h * (1.0h - smoothstep(0.02h, 0.14h, (half)(ring > CM_HILL_FOOT && F.r > CM_LANE + CM_KERB && laid > 0.5 ? F.r - CM_LANE - CM_KERB : 1.0)));

    CMGroundPaint o;
    o.flatColor = col;
    o.paint = paint * 2.0h;
    o.blade = blade;
    o.earth = 1.0h - saturate(stone);
    o.soil = dirtT * 2.0h;
    return o;
}

#endif
