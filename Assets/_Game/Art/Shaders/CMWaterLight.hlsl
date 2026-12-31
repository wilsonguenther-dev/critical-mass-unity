// Water, light and air (WaterLight.cs, off unless asked for). Every number here is a shader global, so no material and no shader
// variant is added, and with _CMWaterLight.x at 0 every caller skips it: the picture is then exactly the one before this file.
// No texture of its own, no compute, nothing past shader model 3.0. Free of engine calls, so preview.sh can draw it as C++.
#ifndef CM_WATER_LIGHT_INCLUDED
#define CM_WATER_LIGHT_INCLUDED

#ifndef CM_TOON_COMMON_INCLUDED   // (CMToonCommon.hlsl has this one already: the bridges read it in every pass)
float4 _CMWaterLight;
#endif
//                 _CMWaterLight: x 1 on / 0 off, y cloud shadow strength, z warm sun and cool shade (less at dusk, none at night), w light on the hill
float4 _CMWaterClock;      // x seconds (slower under reduced motion), y z how far the clouds have drifted (u), w how bright lamps are on the ground
float4 _CMWaterHill;       // x z the hill, z w where its light starts to fall and where it ends (u)
float4 _CMWaterEgg;        // x z the egg, z reach (u), w strength (0 once it has hatched)
float4 _CMWaterTier;       // x 0 Low, 1 Medium, 2 High; y rings in use
float4 _CMWaterRings[8];   // x z where, z when (on the same seconds), w strength

float CMWlHash(float2 p)
{
    float3 a = frac(float3(p.x, p.y, p.x) * 0.1031);
    a += dot(a, a.yzx + 33.33);
    return frac((a.x + a.y) * a.z);
}

float CMWlNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(CMWlHash(i), CMWlHash(i + float2(1.0, 0.0)), f.x), lerp(CMWlHash(i + float2(0.0, 1.0)), CMWlHash(i + float2(1.0, 1.0)), f.x), f.y);
}

/// Worked out at the corners, not at every pixel: x the shadow of a cloud passing (0..1), y the light on the hill (0..1).
half2 CMWlAir(float3 p)
{
    if (_CMWaterLight.x < 0.5) return half2(0.0h, 0.0h);
    float2 q = (p.xz + p.y * float2(0.45, 0.30) - _CMWaterClock.yz) * 0.062;
    float n = CMWlNoise(q) * 0.68 + CMWlNoise(q * 2.3 + float2(5.2, 1.3)) * 0.32;
    float2 h = p.xz - _CMWaterHill.xy;
    return half2((half)smoothstep(0.60, 0.78, n), (half)(1.0 - smoothstep(_CMWaterHill.z, _CMWaterHill.w, length(h))));
}

/// Warm where the sun falls, cooler in the shade, a cloud passing over, a little more light on the hill. lit: 0 shade .. 1 sun.
half3 CMWlLight(half3 c, half lit, half2 air)
{
    half sun = lit * (1.0h - 0.75h * air.x * (half)_CMWaterLight.y);
    half3 m = lerp(half3(0.86h, 0.97h, 1.17h), half3(1.10h, 1.015h, 0.88h), sun);
    m = lerp(half3(1.0h, 1.0h, 1.0h), m, (half)_CMWaterLight.z);
    m *= 1.0h - 0.20h * (half)_CMWaterLight.y * air.x * lit;
    return c * (m * (1.0h + (half)_CMWaterLight.w * (air.y * 1.35h - 0.35h)));
}

/// The ground's own: the light above, then braziers and crystals (lamp: x warm, y cool, painted into the marks map) and the egg.
/// paint: the ground before the time of day, so a lamp at night brings its colour back.
half3 CMWlGround(half3 c, half3 paint, half lit, half2 air, half2 lamp, float2 xz)
{
    c = CMWlLight(c, lit, air);
    float2 e = xz - _CMWaterEgg.xy;
    half egg = (half)saturate(1.0 - dot(e, e) / max(0.01, _CMWaterEgg.z * _CMWaterEgg.z));
    half3 l = half3(1.00h, 0.52h, 0.16h) * lamp.x + half3(0.20h, 0.55h, 1.00h) * lamp.y;
    l = l * (half)_CMWaterClock.w + half3(0.42h, 1.00h, 0.40h) * (egg * egg * (half)_CMWaterEgg.w);
    return c + paint * l;
}

/// Water is slate blue (hue about 211, half the teams' saturation), so blue on the field always means a team.
/// A pool: damp earth, a thin dark land line, a jagged band of white foam about 0.18 u wide, shallows, then deep water with slow light on
/// it, and rings where something stepped or fell in. sim: map place (z down the map). shore: how far the edge is, u, plus 0.5 (GroundMarks
/// writes a distance, not a mask, so the edge stays sharp however near the camera is).
half3 CMWlPool(half3 col, float2 sim, half shore, float2 xz)
{
    float t = _CMWaterClock.x, bend = CMWlNoise(sim * 1.7 + 5.0), fine = CMWlNoise(sim * 8.0 + float2(t * 0.10, -t * 0.07));
    float w = shore - 0.5 + (bend - 0.5) * 0.22 + (fine - 0.5) * 0.06;   // u inside the waterline
    col *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.62h, 0.62h, 0.64h), (half)smoothstep(-0.32, -0.06, w));
    col = lerp(col, half3(0.030h, 0.045h, 0.080h), (half)(smoothstep(-0.045, -0.030, w) * 0.62));
    half inside = (half)smoothstep(-0.012, 0.010, w);
    if (inside <= 0.0h) return col;
    // slow light: two crossing swells, their meeting lines are the bright threads
    float a = CMWlNoise(sim * 2.0 + float2(t * 0.16, t * 0.07)), b = CMWlNoise(sim * 2.7 + float2(-t * 0.10, t * 0.14) + 17.0);
    float depth = w + (a - 0.5) * 0.10;
    half3 water = lerp(half3(0.170h, 0.330h, 0.520h), half3(0.095h, 0.205h, 0.375h), (half)smoothstep(0.19, 0.23, depth));
    water = lerp(water, half3(0.048h, 0.120h, 0.240h), (half)smoothstep(0.32, 0.37, depth));
    half gleam = (half)(1.0 - smoothstep(0.02, 0.09, abs(a + b - 1.0)));
    water += half3(0.11h, 0.17h, 0.23h) * (gleam * 0.70h);
    float band = 0.085 + 0.240 * (fine - 0.5) + 0.100 * (bend - 0.5) + 0.012 * sin(t * 0.9 + bend * 9.0);   // jagged, and in places almost gone
    half foam = (half)smoothstep(band + 0.010, band - 0.012, w);
    foam = max(foam, (half)(0.45 * smoothstep(0.018, 0.006, abs(w - band - 0.055)) * smoothstep(0.42, 0.52, fine)));
    for (int i = 0; i < 8; i++)
    {
        if (i >= (int)_CMWaterTier.y) break;
        float4 r = _CMWaterRings[i];
        float age = t - r.z, d = length(xz - r.xy), k = r.w * saturate(1.0 - age / 1.8) * step(0.0, age);
        float run = 0.10 + age * 0.55;
        foam = max(foam, (half)(k * (1.0 - smoothstep(0.018, 0.050, abs(d - run)))));
        foam = max(foam, (half)(0.6 * k * (1.0 - smoothstep(0.015, 0.045, abs(d - run * 0.55)))));
    }
    water = lerp(water, half3(0.80h, 0.87h, 0.94h), saturate(foam) * 0.92h);
    return lerp(col, water, inside);
}

/// The soft clouds under the islands (the drifting puffs). q: -1..1 over the picture, y up. Returns the light on it (0 underside .. 1
/// top) and how solid it is. Low takes the round shape with a soft rim; the others bite billows into it (Medium one step of noise, High two).
half2 CMWlPuff(float2 q, float seed)
{
    float d = min(min(length(q - float2(-0.42, 0.02)) - 0.40, length(q - float2(0.06, 0.12)) - 0.50), min(length(q - float2(0.48, -0.03)) - 0.36, length(q - float2(0.0, -0.18)) - 0.44));
    if (d > 0.33) return half2(0.0h, 0.0h);   // nothing of it reaches here: most of the picture's corners
    float n = 0.5;
    if (_CMWaterTier.x > 0.5)
    {
        float2 p = q * float2(3.1, 2.3) + seed * 37.0 + _CMWaterClock.x * float2(0.020, 0.013);
        n = CMWlNoise(p);
        if (_CMWaterTier.x > 1.5) n = n * 0.62 + CMWlNoise(p * 2.4 + 9.0) * 0.38;
    }
    float h = (n - 0.5) * 0.7;
    float solid = smoothstep(0.02, -0.46, d + (0.5 - n) * 0.62) * smoothstep(1.0, 0.80, max(abs(q.x), abs(q.y)));
    return half2((half)saturate(0.62 + q.y * 0.75 + h), (half)solid);
}

/// Spray where a fall pours over and mist at its foot: a loose handful of drops, or a slow bank. Returns how solid it is.
half CMWlSpray(float2 q, float seed, float grow, half mist)
{
    float r = length(q), n = CMWlNoise(q * lerp(3.4, 1.7, mist) + seed * 41.0 + grow * float2(0.4, -1.1));
    float body = saturate(1.0 - r);
    return (half)(mist > 0.5h ? body * body * (0.55 + 0.9 * n) : body * (0.25 + 1.1 * n) * smoothstep(0.0, 0.5, body));
}

/// A leaf seen from above turning as it falls (hue under 0.7), or a pale mote. Returns how solid it is.
half CMWlLeaf(float2 q, float hue)
{
    if (hue > 0.7) { float r = saturate(1.0 - length(q) * 1.6); return (half)(r * r); }
    return (half)(smoothstep(0.10, -0.06, abs(q.x) - (1.0 - q.y * q.y) * 0.46) * (0.80 + 0.20 * step(0.05, abs(q.x))));
}

half3 CMWlLeafColour(float hue)
{
    return hue > 0.7 ? half3(0.92h, 0.90h, 0.76h) : hue > 0.45 ? half3(0.62h, 0.42h, 0.08h) : hue > 0.2 ? half3(0.26h, 0.40h, 0.07h) : half3(0.15h, 0.30h, 0.05h);
}

/// Falling water. across: -1..1 over the width, up: 0 at the foot .. 1 at the top. a, b: two reads of the paint sheet's running water
/// (CMWlFallUv says where; Low hands the first one in twice). mist: what it fades into. Returns the colour; cut under 0 = no water here.
float2 CMWlFallUv(float across, float drop, float place, float layer)
{
    float fallen = drop > 0.0 ? sqrt(drop + 0.35) : 0.592 + drop * 0.845;   // drop: u below the lip (under 0: the run-up on the grass). It speeds up as it falls: the bands stretch towards the foot
    return layer < 0.5 ? float2(across * 0.17 + place, fallen * 0.34 - _CMWaterClock.x * 0.20) : float2(across * 0.33 + place * 1.7 + 0.31, fallen * 0.50 - _CMWaterClock.x * 0.34);
}

half3 CMWlFall(float across, float up, half a, half b, half3 mist, out float cut)
{
    float edge = 1.0 - abs(across), low = 1.0 - up;
    half band = smoothstep(0.42h, 0.56h, a), strand = smoothstep(0.55h, 0.66h, b);
    half3 c = lerp(half3(0.092h, 0.200h, 0.375h), half3(0.165h, 0.312h, 0.512h), band);
    c = lerp(c, half3(0.270h, 0.435h, 0.640h), smoothstep(0.58h, 0.66h, a) * 0.9h);
    c = lerp(c, half3(0.500h, 0.640h, 0.790h), strand);
    half foam = (half)smoothstep(0.15, 0.03, edge - 0.16 * b);                                          // a white broken rim
    foam = max(foam, (half)(smoothstep(0.966, 0.980, up + 0.010 * a) * smoothstep(1.018, 1.004, up - 0.010 * b)));   // a collar of foam where it pours over
    foam = max(foam, (half)smoothstep(0.30, 0.10, up + 0.16 * a));                                      // and where it lands
    c = lerp(c, half3(0.690h, 0.785h, 0.890h), foam * (0.55h + 0.45h * b));
    float ragged = edge - (0.05 + 0.34 * low * low) * (1.15 - b);
    float torn = b + 0.30 * a - 0.80 * smoothstep(0.42, 0.0, up);                                       // strands, then drops, then nothing
    cut = min(min(ragged, torn + 0.02), 1.092 - 0.05 * b - 0.05 * across * across - up);                // the last term: where it wells up out of the grass
    return lerp(c, mist, (half)smoothstep(0.55, 0.02, up) * 0.80h);
}

/// The drop: two layers of cloud painted on the one floor that is already there. The far one lies CM_WL_FAR u further down and is shifted
/// along the view, so it slides at about a third of the ground's speed as the camera moves: that is what makes it read as deep. Low takes four
/// steps of noise, Medium five, High six; the floor it replaces took five. c: the fogged floor (it follows the time of day). toEye: to the camera.
#define CM_WL_FAR 32.0
half3 CMWlClouds(half3 c, float3 p, float3 toEye)
{
    bool more = _CMWaterTier.x > 0.5;
    float2 f = (p.xz - toEye.xz * (CM_WL_FAR / max(1.0, toEye.y)) - _CMWaterClock.yz * 0.3) * 0.050;
    float m = CMWlNoise(f + 0.25 * sin(f.yx * 1.9 + 1.0));
    if (_CMWaterTier.x > 1.5) m = m * 0.66 + CMWlNoise(f * 2.3 + 11.0) * 0.34;
    half3 deep = c * half3(0.42h, 0.60h, 0.78h);
    half3 sea = lerp(deep, c * half3(0.80h, 0.90h, 0.98h), (half)smoothstep(0.36, 0.66, m));
    float2 q = (p.xz - _CMWaterClock.yz) * 0.085;
    q += 0.22 * sin(q.yx * 2.3 + float2(0.7, 2.1));
    float low = CMWlNoise(q) * 0.62 + CMWlNoise(q * 2.2 + float2(7.0, 3.0)) * 0.38, n = low, l = CMWlNoise(q - float2(0.24, 0.15));
    if (more) n = low * 0.86 + CMWlNoise(q * 4.7 + float2(1.0, 9.0)) * 0.14;
    half cover = (half)smoothstep(0.51, 0.66, n) * 0.92h, lit = (half)saturate((low - l) * 1.6 + 0.5);
    half3 pale = min(half3(1.0h, 1.0h, 1.0h), (c * 0.62h + dot(c, half3(0.2126h, 0.7152h, 0.0722h)) * half3(0.44h, 0.46h, 0.48h)) * (0.82h + 0.38h * lit));
    return lerp(sea, pale, cover);
}

/// How far the mist climbs the rock here (u): the fog's own heights stay, it only reaches up in slow tongues.
float CMWlRise(float3 p)
{
    return 1.5 * CMWlNoise((p.xz + p.y * float2(0.3, 0.2) - _CMWaterClock.yz * 0.6) * 0.42);
}

#endif
