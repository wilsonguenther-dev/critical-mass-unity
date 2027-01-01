// The world beyond the map (Backdrop2.cs, behind its switch): one sky, one sea of cloud and one air for everything out there, so an
// island, a cloud and the horizon behind them always belong together. Used by CM/Backdrop (sky, clouds, far islands), by the cloud floor
// (CMToon, only while _CMBackdrop.x is on) and by CM/WorldBeyond for the haze on the near islands. Colours are linear: day, dusk, night.
// No texture. Visual only.
#ifndef CM_BACKDROP_INCLUDED
#define CM_BACKDROP_INCLUDED

float4 _CMBackdrop;   // x 1 = on, y detail (0 Low, 1 Medium, 2 High), z y of the cloud floor

#ifndef CM_BACKDROP_HAS_AMBIENT
float4 _CMAmbient;    // w 0 day, 0.5 dusk, 1 night (TimeOfDayDirector)
float _CMAmbientTime;
#endif

half3 CMBdTime()
{
    half n = (half)saturate(_CMAmbient.w * 2.0 - 1.0), d = (half)saturate(1.0 - _CMAmbient.w * 2.0);
    return half3(d, 1.0h - d - n, n);
}

half3 CMBdZenith(half3 w) { return half3(0.102h, 0.323h, 0.708h) * w.x + half3(0.102h, 0.098h, 0.305h) * w.y + half3(0.004h, 0.007h, 0.037h) * w.z; }   // the top of the sky
half3 CMBdMiddle(half3 w) { return half3(0.347h, 0.597h, 0.855h) * w.x + half3(0.462h, 0.262h, 0.392h) * w.y + half3(0.013h, 0.023h, 0.098h) * w.z; }
half3 CMBdHorizon(half3 w) { return half3(0.672h, 0.815h, 0.905h) * w.x + half3(0.871h, 0.497h, 0.352h) * w.y + half3(0.036h, 0.063h, 0.195h) * w.z; }   // where sky and sea meet: the lightest thing out there
half3 CMBdGlow(half3 w) { return half3(1.000h, 0.871h, 0.644h) * w.x + half3(1.000h, 0.597h, 0.314h) * w.y + half3(0.127h, 0.188h, 0.347h) * w.z; }   // round the sun, or the moon
half3 CMBdCloudLit(half3 w) { return half3(1.000h, 0.973h, 0.905h) * w.x + half3(0.965h, 0.672h, 0.521h) * w.y + half3(0.144h, 0.212h, 0.429h) * w.z; }
half3 CMBdCloudShade(half3 w) { return half3(0.397h, 0.552h, 0.776h) * w.x + half3(0.275h, 0.205h, 0.407h) * w.y + half3(0.023h, 0.040h, 0.144h) * w.z; }
half3 CMBdSeaGap(half3 w) { return half3(0.266h, 0.497h, 0.776h) * w.x + half3(0.231h, 0.159h, 0.361h) * w.y + half3(0.010h, 0.020h, 0.091h) * w.z; }   // between the clouds of the sea
half3 CMBdSun(half3 w) { return half3(1.000h, 0.965h, 0.888h) * w.x + half3(1.000h, 0.745h, 0.552h) * w.y + half3(0.323h, 0.423h, 0.672h) * w.z; }   // what light does to a surface
half3 CMBdShadow(half3 w) { return half3(0.565h, 0.521h, 0.597h) * w.x + half3(0.386h, 0.275h, 0.423h) * w.y + half3(0.102h, 0.136h, 0.305h) * w.z; }

float CMBdHash(float2 p)
{
    float3 a = frac(float3(p.x, p.y, p.x) * 0.1031);
    a += dot(a, a.yzx + 33.33);
    return frac((a.x + a.y) * a.z);
}

float CMBdNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(CMBdHash(i), CMBdHash(i + float2(1.0, 0.0)), f.x), lerp(CMBdHash(i + float2(0.0, 1.0)), CMBdHash(i + float2(1.0, 1.0)), f.x), f.y);
}

/// Sky by height: e the view's upward part (sine of the elevation), side -1..1 how much it looks toward the light (flat bearing).
half3 CMBdSky(half3 w, float e, float side)
{
    float up = max(e, 0.0);
    half3 c = lerp(CMBdHorizon(w), CMBdMiddle(w), (half)smoothstep(0.0, 0.26, up));
    c = lerp(c, CMBdZenith(w), (half)smoothstep(0.16, 0.85, up));
    half close = (half)(saturate(side * 0.5 + 0.5) * smoothstep(0.42, 0.0, up));
    return lerp(c, CMBdGlow(w), close * close * 0.55h);
}

/// The air in front of something far: the sky behind it, a little bluer, so land stands out from the pale horizon.
half3 CMBdAir(half3 w, float e, float side) { return lerp(CMBdSky(w, e, side), CMBdMiddle(w), 0.45h); }

/// The sea of cloud, painted on its flat floor: broad soft swells with blue between them that calm down with distance and end in exactly
/// the colour the sky has at the horizon. p: on the floor (x z). far: u from the camera.
half3 CMBdSea(half3 w, float2 p, float dist, float side)
{
    float2 q = p + float2(1.1, 0.5) * _CMAmbientTime;
    float n = CMBdNoise(q * 0.034);
    if (_CMBackdrop.y > 0.5) n = n * 0.70 + CMBdNoise(q * 0.097 + 7.0) * 0.30;
    n = lerp(n, 0.55, smoothstep(120.0, 420.0, dist));
    half3 c = lerp(CMBdSeaGap(w), CMBdCloudShade(w), (half)smoothstep(0.26, 0.44, n));
    c = lerp(c, CMBdCloudLit(w), (half)smoothstep(0.50, 0.80, n) * 0.85h);
    return lerp(c, CMBdSky(w, 0.0, side), (half)(1.0 - exp(-dist / 210.0)));
}

/// The cloud floor of the map: as it is for a camera high above, this sea for one that stands on the ground and for what lies far off.
half3 CMBdFloor(half3 close, float3 p, float3 cam, float3 light)
{
    float dist = length(p.xz - cam.xz), from = lerp(18.0, 75.0, smoothstep(9.0, 16.0, cam.y));
    half k = (half)smoothstep(from, from * 2.2, dist);
    if (k <= 0.0h) return close;
    float2 d = (p.xz - cam.xz) / max(dist, 0.01);
    return lerp(close, CMBdSea(CMBdTime(), p.xz, dist, dot(d, normalize(light.xz + float2(1e-4, 0.0)))), k);
}

#endif
