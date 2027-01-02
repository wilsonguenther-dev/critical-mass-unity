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
float4 _CMLiving;          // the living world (AmbientLife.cs, LivingWorld; off unless asked for): x shore foam and swell, y glints; all 0 when off

#define CM_WL_FALL_ROWS 11.0   // pieces of a fall's strip, top to bottom (WaterLight.FallRows)
#define CM_WL_FALL_LEAD 0.4    // the part of it, on tau's scale, that is still the stream on the ground (WaterLight.FallLead)
#define CM_WL_FALL_RUN 3.0     // u on tau's scale there: the run is 1.2 u long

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
    half tint = (half)_CMWaterLight.z * saturate(1.0h - air.y * 2.5h);   // none on the hill: its stone stays as calm as it is painted
    half much = (1.0h - 0.20h * (half)_CMWaterLight.y * air.x * lit) * (1.0h + (half)_CMWaterLight.w * (air.y * 1.35h - 0.35h));
    // cool (0.86 0.97 1.17) in the shade to warm (1.10 1.015 0.88) in the sun, written as steps away from 1
    return c * ((half3(0.24h, 0.045h, -0.29h) * (sun * tint) + half3(-0.14h, -0.03h, 0.17h) * tint + 1.0h) * much);
}

/// The ground's own: the light above, then braziers and crystals (lamp: x warm, y cool, painted into the marks map) and the egg.
/// paint: the ground before the time of day, so a lamp at night brings its colour back.
half3 CMWlGround(half3 c, half3 paint, half lit, half2 air, half2 lamp, float2 xz)
{
    c = CMWlLight(c, lit, air);
    float2 e = xz - _CMWaterEgg.xy;
    half egg = (half)saturate(1.0 - dot(e, e) / max(0.01, _CMWaterEgg.z * _CMWaterEgg.z));
    half3 l = (half3(1.00h, 0.52h, 0.16h) * lamp.x + half3(0.20h, 0.55h, 1.00h) * lamp.y) * (1.0h - 0.6h * air.y);
    l = l * (half)_CMWaterClock.w + half3(0.42h, 1.00h, 0.40h) * (egg * egg * (half)_CMWaterEgg.w);
    return c + paint * l;
}

/// Water is slate blue (hue about 208, half the teams' saturation), so blue on the field always means a team.
/// A pool: a damp rim on the ground, one thin soft lighter edge broken in places, a calm surface a little deeper in the middle, a small slow
/// highlight, and rings only where something stepped or fell in. sim: map place (z down the map). shore: how far the edge is, u, plus 0.5
/// (GroundMarks writes a distance, not a mask, so the edge stays sharp however near the camera is).
half3 CMWlPool(half3 col, float2 sim, half shore, float2 xz)
{
    float t = _CMWaterClock.x, bend = CMWlNoise(sim * 2.6 + 5.0), fine = CMWlNoise(sim * 7.0 + 11.0);
    float w = shore - 0.5 + (bend - 0.5) * 0.20 + (fine - 0.5) * 0.07;   // u inside the waterline
    // Between stones (grey or sand, never green) the water runs out along the joints and the slabs beside it are dark and wet to a clean line; on grass the damp fades out.
    half stone = (half)smoothstep(0.02, 0.14, (col.r * 1.06h - col.g) / max(0.02h, col.r)), bright = dot(col, half3(0.2126h, 0.7152h, 0.0722h));
    w += stone * clamp(0.30 - bright, -0.03, 0.06);
    float damp = lerp(smoothstep(-0.30, -0.08, w + (fine - 0.5) * 0.10), smoothstep(-0.20, -0.16, w + (bend - 0.5) * 0.16), stone);
    col *= lerp(half3(1.0h, 1.0h, 1.0h), lerp(half3(0.42h, 0.44h, 0.49h), half3(0.46h, 0.50h, 0.58h), stone), (half)damp);
    half inside = (half)smoothstep(-0.010, 0.012, w);
    if (inside <= 0.0h) return col;
    float swell = CMWlNoise(sim * 1.3 + float2(t * 0.06, -t * 0.04));
    half3 water = lerp(half3(0.118h, 0.222h, 0.415h), half3(0.060h, 0.136h, 0.290h), (half)smoothstep(0.22, 0.45, w + (swell - 0.5) * 0.16));
    float edge = smoothstep(0.225, 0.165, w + (fine - 0.5) * 0.06) * smoothstep(0.34, 0.52, CMWlNoise(sim * 2.1 + float2(31.0, t * 0.05)));
    water = lerp(water, half3(0.330h, 0.480h, 0.680h), (half)(edge * 0.80));
    // the sky on it: one or two short flat strokes that wander (across the picture, so along x + z of the map)
    float2 s = float2(sim.x + sim.y, (sim.x - sim.y) * 3.2) * 0.9;
    float sky = CMWlNoise(s + float2(t * 0.10, t * 0.03) + 40.0);
    water = lerp(water, half3(0.420h, 0.570h, 0.760h), (half)(smoothstep(0.80, 0.86, sky) * smoothstep(0.20, 0.28, w) * 0.60));
    [branch] if (_CMLiving.x > 0.5)
    {
        // The living world. A slow swell: long low ridges that roll one way across the water, a few percent lighter and darker, none at the rim.
        float roll = sin(dot(sim, float2(2.1, 1.3)) - t * 0.9 + bend * 2.5);
        water *= (half)(1.0 + 0.05 * roll * smoothstep(0.08, 0.30, w));
        // Foam at the waterline: a thin pale line, broken in places, that laps up the shore and back. Pale and grey, never white or cyan,
        // so it stays quieter than any fighter standing beside it.
        float lap = 0.045 + 0.035 * sin(t * 0.85 + bend * 5.0 + fine * 2.0);
        float band = 1.0 - smoothstep(0.012, 0.045, abs(w - lap));
        float broken = smoothstep(0.36, 0.60, CMWlNoise(sim * 5.5 + float2(t * 0.22, -t * 0.15)));
        water = lerp(water, half3(0.600h, 0.680h, 0.740h), (half)(band * broken * 0.50));
        [branch] if (_CMLiving.y > 0.5)
        {
            // Glints: here and there the sun catches a small soft point on the water for a moment. Cells of a quarter unit that drift slowly.
            float2 g = sim * 4.0 + float2(t * 0.12, t * 0.05), cell = floor(g);
            float h = CMWlHash(cell + 71.0);
            float blink = saturate(sin(t * 2.1 + h * 40.0) * 2.5 - 1.5) * step(0.88, h);
            float2 dp = g - cell - (0.25 + 0.5 * float2(h, frac(h * 7.31)));
            float spot = saturate(1.0 - dot(dp, dp) * 40.0);
            water += half3(0.30h, 0.32h, 0.32h) * (half)(blink * spot * smoothstep(0.12, 0.30, w));
        }
    }
    float ring = 0.0;
    for (int i = 0; i < 8; i++)
    {
        if (i >= (int)_CMWaterTier.y) break;
        float4 r = _CMWaterRings[i];
        float age = t - r.z, d = length(xz - r.xy), k = r.w * saturate(1.0 - age / 1.8) * step(0.0, age);
        float run = 0.10 + age * 0.55;
        ring = max(ring, k * (1.0 - smoothstep(0.018, 0.050, abs(d - run))));
        ring = max(ring, 0.6 * k * (1.0 - smoothstep(0.015, 0.045, abs(d - run * 0.55))));
    }
    water = lerp(water, half3(0.62h, 0.76h, 0.87h), (half)saturate(ring) * 0.85h);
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

/// Falling water, one strip of soft sprites for each fall (CMAmbientSprite kind 12). It leaves the lip flat and bends down as thrown water does,
/// and below the lip it turns its face to the camera, so it has a body from every side. tau: under 0 the run over the lip, then 0 at the lip
/// .. 1 at the end, even in time, so whatever is painted along it speeds up as it falls. lip: world, way: the way it pours (x z), right: the camera's.
float3 CMWlFallAt(float3 lip, float2 way, float halfWide, float len, float across, float tau, float3 right)
{
    float2 rim = float2(way.y, -way.x), flat = normalize(right.xz + float2(1e-4, 0.0));
    rim *= dot(rim, flat) < 0.0 ? -1.0 : 1.0;
    float turn = smoothstep(0.0, 0.42, tau) * 0.85, t = max(tau, 0.0);
    float2 wide = normalize(lerp(rim, flat, turn));
    float reach = tau < 0.0 ? tau * CM_WL_FALL_RUN : 0.95 * t;
    reach += turn * halfWide * abs(dot(flat, way));   // clear of the rock on the side that turns back
    float2 xz = way * reach + wide * (across * halfWide * (0.96 + 0.10 * t * t));
    xz -= wide * (across * halfWide * 0.40 * smoothstep(0.15, 1.0, -tau / CM_WL_FALL_LEAD));   // as narrow as the stream it comes from (GroundMarks.Feed)
    return float3(lip.x + xz.x, lip.y - len * t * t + 0.03 * (1.0 - smoothstep(0.0, 0.3, t)), lip.z + xz.y);
}

/// Its colour (x y z) and how solid it is (w). One calm blue, a little deeper at the sides so it looks round; long soft streaks that run with
/// the water; a soft crest at the lip; the foot pales into the cloud and is gone before the strip ends. On the ground it has the stream's own
/// slate, and it pales as it bends over. Its body is no brighter than a fighter in the sun. place: which fall. Low takes one noise, others two.
half4 CMWlFall(float across, float tau, float place)
{
    float t = _CMWaterClock.x, a = CMWlNoise(float2(across * 3.1 + place * 17.0, tau * 1.25 - t * 0.62)), b = a;
    if (_CMWaterTier.x > 0.5) b = CMWlNoise(float2(across * 7.5 + place * 31.0 + 5.0, tau * 1.9 - t * 0.95));
    float n = a * 0.55 + b * 0.45, side = abs(across), edge = 1.0 - side;
    half3 c = lerp(half3(0.135h, 0.275h, 0.520h), half3(0.205h, 0.370h, 0.620h), (half)smoothstep(0.34, 0.48, n));
    c = lerp(c, half3(0.360h, 0.535h, 0.750h), (half)(smoothstep(0.55, 0.66, n + 0.10 * (1.0 - side)) * 0.85));
    c = lerp(c, half3(0.100h, 0.215h, 0.440h), (half)(smoothstep(0.58, 0.90, side + (a - 0.5) * 0.30) * 0.70));   // the sides turn away
    c = lerp(c, half3(0.560h, 0.720h, 0.860h), (half)(smoothstep(0.13, 0.03, abs(tau - 0.07 - 0.05 * b)) * (0.25 + 0.55 * b)));   // where it bends over the lip
    c = lerp(c, half3(0.560h, 0.735h, 0.900h), (half)smoothstep(0.62, 1.0, tau + (b - 0.5) * 0.3) * 0.7h);                // white as it breaks up
    c = lerp(lerp(half3(0.075h, 0.158h, 0.325h), half3(0.230h, 0.360h, 0.550h), (half)smoothstep(0.55, 0.68, n)), c, (half)smoothstep(-0.16, 0.10, tau));   // the stream
    float solid = smoothstep(0.03, 0.13, edge - 0.17 * (1.0 - a) - 0.10 * tau * b);
    solid *= smoothstep(-1.0, -0.45, tau / CM_WL_FALL_LEAD - 0.5 * across * across);
    solid *= smoothstep(0.0, 0.42, n * 0.9 + 0.20 + 0.45 * smoothstep(0.55, 0.30, tau) - 1.15 * smoothstep(0.50, 1.0, tau));                                  // strands, then mist, then nothing
    return half4(c, (half)(solid * 0.97));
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
    half3 o = lerp(sea, pale, cover);
    if (more) o += (half)((CMWlHash(p.xz * 61.7) - 0.5) * 0.007);   // under one step of the screen's: no rings where the blue changes slowly
    return o;
}

/// How far the mist climbs the rock here (u): the fog's own heights stay, it only reaches up in slow tongues.
float CMWlRise(float3 p)
{
    return 1.5 * CMWlNoise((p.xz + p.y * float2(0.3, 0.2) - _CMWaterClock.yz * 0.6) * 0.42);
}

#endif
