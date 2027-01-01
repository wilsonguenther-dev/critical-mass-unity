// What a match leaves on the ground (BattleMarks.cs fills the map, GroundPaint.cs uploads it; the switch is GroundMarks.On).
// One read of a small map over the island: R wear, G scorch, B how broken, A dents (0.5 = flat). Here the numbers
// become paint, in the manner of what lies there: grass is trodden yellow, then torn off the earth in clumps with a dark edge; stone is
// scuffed pale; planks are scratched. Three clear tones each, like the rest of the island, and never black: marks are quieter than
// fighters, rings and warnings, which are drawn later and brighter.
// Kept free of engine calls, so the drawings on a plain Mac use this very file.
#ifndef CM_BATTLE_MARKS_INCLUDED
#define CM_BATTLE_MARKS_INCLUDED

float4 _CMWearRect;   // sim x0, z0, 1 / width, 1 / height; all 0 (never set) = no marks

float CMMarkHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float CMMarkNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(CMMarkHash(i), CMMarkHash(i + float2(1.0, 0.0)), f.x), lerp(CMMarkHash(i + float2(0.0, 1.0)), CMMarkHash(i + float2(1.0, 1.0)), f.x), f.y);
}

// How far a place is from the nearest border between two of the pieces broken ground falls into (u, near enough), pieces about 0.8 u.
float CMMarkPieces(float2 sim)
{
    float2 x = sim * 1.25, n = floor(x), f = x - n;
    float a = 8.0, b = 8.0;
    [unroll] for (int j = -1; j <= 1; j++)
    [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 g = float2(i, j);
        float h = CMMarkHash(n + g);
        float2 r = g + 0.12 + 0.76 * float2(h, frac(h * 57.31)) - f;
        float d = dot(r, r);
        if (d < a) { b = a; a = d; } else b = min(b, d);
    }
    return (sqrt(b) - sqrt(a)) * 0.40;
}

bool CMAnyMark(half4 m) { return m.r + m.g + m.b + abs(m.a - 0.5h) * 3.0h > 0.05h; }

// c the painted surface before light; m the map; blade 0..1 the height of the grass here (0.5 where there is none);
// earth 1 = grass or soil, 0 = stone; soilPaint the brush strokes of bare earth (1 = flat); wood 1 = planks; keep = how much of all this may show (less on a team's colour).
half3 CMBattleGround(half3 c, float2 sim, half4 m, half blade, half earth, half3 soilPaint, half wood, half keep)
{
    half coarse = (half)CMMarkNoise(sim * 3.3);
    float2 turned = float2(sim.x * 0.80 - sim.y * 0.60, sim.x * 0.60 + sim.y * 0.80);   // so that no edge runs along the noise's own squares
    half fine = (half)CMMarkNoise(turned * 7.3 + coarse * 1.7 + 31.0);
    half3 was = c;
    half worn = m.r + ((blade - 0.5h) * 0.34h + (coarse - 0.5h) * 0.20h) * step(0.02h, m.r);

    // Grass: trodden, then torn.
    half trod = smoothstep(0.20h, 0.27h, worn), bare = smoothstep(0.44h, 0.49h, worn), deep = smoothstep(0.82h, 0.87h, worn);
    half3 g = c * lerp(half3(1.0h, 1.0h, 1.0h), half3(1.08h, 0.92h, 0.72h), trod);
    g *= 1.0h - 0.30h * smoothstep(0.38h, 0.43h, worn) * (1.0h - bare);
    half3 soil = half3(0.285h, 0.168h, 0.086h) * soilPaint * (0.84h + 0.16h * smoothstep(0.46h, 0.54h, fine) + 0.16h * coarse);
    g = lerp(g, soil, bare);
    g *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.66h, 0.62h, 0.62h), deep);

    // Stone: short pale scratches, each patch of them its own way, more the more it was fought on; much fought on, a breath of earth too.
    float2 along = CMMarkNoise(sim * 1.3 + 7.0) > 0.5 ? float2(sim.x * 0.92 + sim.y * 0.39, sim.y * 0.92 - sim.x * 0.39)
                                                      : float2(sim.y * 0.77 - sim.x * 0.64, sim.x * 0.77 + sim.y * 0.64);
    half scuff = smoothstep(0.66h, 0.71h, m.r * 0.30h + (half)CMMarkNoise(along * float2(1.9, 11.0)) * 0.62h);
    half3 s = lerp(c, c * half3(0.89h, 0.85h, 0.79h), smoothstep(0.50h, 0.58h, m.r * 0.90h + (coarse - 0.5h) * 0.36h));
    s = lerp(s, c * 1.13h + 0.022h, scuff);

    // Planks: pale scratches along the way people walk.
    half scratch = smoothstep(0.60h, 0.66h, m.r * 0.50h + (half)CMMarkNoise(float2((sim.x + sim.y) * 1.3, (sim.x - sim.y) * 11.0)) * 0.62h);
    half3 p = lerp(c, c * 1.22h + 0.012h, scratch);

    c = lerp(lerp(s, p, wood), g, earth);

    // Dents and rims: one lighter and one darker tone.
    half lean = (m.a - 0.5h) * 2.0h + (fine - 0.5h) * 0.05h;
    c *= 1.0h + 0.20h * smoothstep(0.10h, 0.15h, lean);
    c *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.70h, 0.69h, 0.74h), smoothstep(0.10h, 0.15h, -lean));

    // Scorch: two warm browns with a ragged edge, the surface still shows through.
    half burnt = m.g + ((coarse - 0.5h) * 0.42h + (blade - 0.5h) * 0.26h) * step(0.02h, m.g);
    c = lerp(c, c * half3(0.60h, 0.52h, 0.47h) + half3(0.012h, 0.008h, 0.006h), smoothstep(0.26h, 0.32h, burnt));
    c = lerp(c, c * half3(0.62h, 0.58h, 0.56h) + half3(0.014h, 0.009h, 0.007h), smoothstep(0.62h, 0.68h, burnt));

    // Cracks: a warm dark line with a pale lip.
    [branch] if (m.b > 0.05h)
    {
        half away = (half)CMMarkPieces(sim + (float2(coarse, fine) - 0.5) * 0.14), wide = min(0.052h, 0.078h * (m.b - 0.10h));
        c *= 1.0h + 0.12h * (1.0h - smoothstep(wide + 0.030h, wide + 0.045h, away)) * step(0.10h, m.b);
        c = lerp(c, c * 0.22h + half3(0.022h, 0.014h, 0.012h), (1.0h - smoothstep(wide - 0.008h, wide + 0.008h, away)) * smoothstep(0.10h, 0.16h, m.b) * 0.74h);
    }
    return lerp(was, c, keep);
}

#endif
