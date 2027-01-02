// What stands in front of a hidden body is opened in one clean round window, never in dots (SceneryFade.cs, GroundView.cs set the
// globals once a frame, outside any per-material buffer; all zero = no effect at all, the pixel path is unchanged).
//   _CMFadeVol[i], _CMFadeVolY[i], _CMFadeVolCount (<= 8), two kinds by _CMFadeVolY[i].w:
//     0 a window: Vol = world x, world z, radius now (it opens from 0), - ; VolY = world y of the body's middle, lowest y ever cut,
//       how much stays standing on the ground. Cut is only what is nearer to the camera than the body, inside the circle round it on
//       the screen, above both limits: so the ground, a ledge's side and whatever is behind him stay whole.
//     1 a whole upright cylinder (the lens is inside a crown): Vol = x, z, radius ; VolY = bottom, top, what stays standing.
//     Whose a pixel is (FadeOwner.cs): a whole cylinder (Vol.w = its piece's number) takes only that piece, a window with Vol.w 1 only
//     the groves; owner 0 or 1 = nobody's, -1 = drawn with the effects' shader (the groves).
//   _CMGone[i], _CMGoneCount (<= 16) : the pieces that go as a whole in third person (PieceGhost.cs): x the piece's number, y how far it has
//     gone (0..1). Its own group leaves it out (CMToonPositionCS) and PieceGhost draws it see-through, so nothing is ever cut open.
//   _CMFadeLens    : xyz = the lens, w = radius: any surface this close to the lens is not drawn
//   _CMFadeSelf    : xyz = the local fighter's feet, w = radius of his keep capsule (2.6 u tall)
//   _CMFadeCam / _CMFadeTarget / _CMFadeKeep : the low views' line from the lens to the followed fighter (GroundView.SetFade)
//   _CMGroundTex, _CMGroundInfo : the ground's height, one texel a cell (FadeGround.cs); Info = width, height, 1 when set
//   _CMKeepWhole[i], _CMKeepWholeCount (<= 16) : world x, world z, radius of what the player is sent to (KeepWhole.cs): the pillar, the
//     hill's stones, the egg's stand. Neither a window nor the line cuts inside; only a lens standing in the stone itself still does.
// Bodies (fighters, their gear, the kaiju) are never cut by a window or by the line, so nobody has holes in him.
#ifndef CM_FADE_VOLUMES_INCLUDED
#define CM_FADE_VOLUMES_INCLUDED

float4 _CMFadeVol[8];
float4 _CMFadeVolY[8];
float _CMFadeVolCount;
float4 _CMFadeLens;
float4 _CMFadeSelf;
float4 _CMFadeCam;
float4 _CMFadeTarget;
float4 _CMFadeKeep;
Texture2D<float> _CMGroundTex;
float4 _CMGroundInfo;
float4 _CMKeepWhole[16];
float _CMKeepWholeCount;
float4 _CMGone[16];
float _CMGoneCount;
float4 _CMGhostBody;   // BodyGhost.cs: how see-through the young kaiju (x) and the grown one outside its window (y) are; what is left of the grown one in the window (z)
float4 _CMGhostWindow;   // the window in the grown one: the middle of the fighter (world), its radius there; 0 = none
// Stone between the third-person lens and a body (StoneGhost.cs; all zero = off): A = world x, z of the lens, of the body; B = how far open, his feet's height,
// [0]: 1 while stone is near the lens, [1]: how far the lens goes in the next moment (world x, z).
float4 _CMGhostA[2];
float4 _CMGhostB[2];
// The egg and its stand go as one (StoneGhost.EggShare): world x, z of its middle, how see-through it is, 1 while it is there.
float4 _CMGhostEgg;
// Above 0 on the lowest pictures (StoneGhost.Plain): stone is simply not drawn where it would be at least this see-through, and nothing is drawn twice.
float _CMGhostPlain;

// How far the piece with this number has gone (0 = it is there).
float CMGoneShare(float owner)
{
    if (_CMGoneCount < 0.5 || owner < 1.5) return 0.0;
    int n = (int)min(_CMGoneCount, 16.0);
    for (int i = 0; i < n; i++) if (abs(_CMGone[i].x - owner) < 0.5) return _CMGone[i].y;
    return 0.0;
}

bool CMFadeInSelf(float3 p)
{
    if (_CMFadeSelf.w <= 0.0) return false;
    float2 d = p.xz - _CMFadeSelf.xz;
    return dot(d, d) < _CMFadeSelf.w * _CMFadeSelf.w && p.y > _CMFadeSelf.y - 0.3 && p.y < _CMFadeSelf.y + 2.6;
}

// How far a point stands above the ground of its own cell; a large number off the map or without the map's heights.
float CMAboveGround(float3 p)
{
    float2 c = float2(p.x, -p.z);
    if (_CMGroundInfo.z < 0.5 || c.x < 0.0 || c.y < 0.0 || c.x >= _CMGroundInfo.x || c.y >= _CMGroundInfo.y) return 1000.0;
    return p.y - _CMGroundTex.Load(int3((int2)c, 0));
}

// How see-through stone is at this point (0..1): a strip from the lens to the body, soft at both sides, and a soft disc round the lens itself
// and where it will be in a moment, so that what it is about to enter is gone before it does. Never the stone's foot. StoneGhost.Share and Disc.
float CMGhostShare(float3 p)
{
    float most = 0.0;
    if (_CMGhostB[0].z > 0.0)
    {
        float2 away = p.xz - _CMGhostA[0].xy, go = _CMGhostB[1].zw;
        away -= go * saturate(dot(away, go) / max(dot(go, go), 1e-4));
        most = _CMGhostB[0].z * (1.0 - smoothstep(1.3, 2.2, length(away)));
    }
    for (int i = 0; i < 2; i++)
    {
        if (_CMGhostB[i].x <= 0.0) continue;
        float2 a = _CMGhostA[i].xy, s = _CMGhostA[i].zw - a;
        float far = max(length(s), 1e-3);
        s /= far;
        float2 d = p.xz - a;
        float along = dot(d, s);
        if (along < -1.2 || along > far) continue;
        most = max(most, _CMGhostB[i].x * (1.0 - smoothstep(1.5, 2.4, abs(d.x * s.y - d.y * s.x))) * smoothstep(0.2, 0.45, far - along));
    }
    if (_CMGhostEgg.w > 0.5) most = lerp(_CMGhostEgg.z, most, smoothstep(1.1, 1.5, length(p.xz - _CMGhostEgg.xy)));
    return most > 0.0 ? most * smoothstep(0.2, 0.5, CMAboveGround(p)) : 0.0;
}

// How near a point is to where stone is cut (1 at the soft edge, 0 from 4 u beside the line on): what one looks into there is not left in the dark.
// Nothing beyond StoneGhost.NearWide: the parts of a group further off are drawn without it.
float CMGhostNear(float3 p)
{
    float most = _CMGhostB[0].z > 0.0 ? _CMGhostB[0].z * (1.0 - smoothstep(2.2, 3.8, length(p.xz - _CMGhostA[0].xy))) : 0.0;
    for (int i = 0; i < 2; i++)
    {
        if (_CMGhostB[i].x <= 0.0) continue;
        float2 a = _CMGhostA[i].xy, s = _CMGhostA[i].zw - a;
        float far = max(length(s), 1e-3);
        s /= far;
        float2 d = p.xz - a;
        float along = dot(d, s);
        if (along < -1.2) continue;
        most = max(most, _CMGhostB[i].x * (1.0 - smoothstep(2.4, 4.0, abs(d.x * s.y - d.y * s.x))) * smoothstep(0.0, 0.8, far - along));
    }
    return most;
}

// What is left of a stone where it is wholly see-through: least in front of the body, nothing right at the lens, nothing high over the
// bodies (a tower's roof would stand in the sky by itself). StoneGhost.LeftAt.
float CMGhostLeft(float3 p)
{
    float3 lens = _WorldSpaceCameraPos, ray = p - lens;
    float far = max(length(ray), 1e-3), left = 0.22, feet = 1000.0;
    ray /= far;
    for (int i = 0; i < 2; i++)
    {
        if (_CMGhostB[i].x <= 0.0) continue;
        float3 body = float3(_CMGhostA[i].z, _CMGhostB[i].y + 1.1, _CMGhostA[i].w) - lens;
        left = min(left, lerp(0.10, 0.22, smoothstep(0.7, 1.6, length(body - ray * dot(body, ray)))));
        feet = min(feet, _CMGhostB[i].y);
    }
    if (feet > 999.0) feet = lens.y - 3.0;
    return left * smoothstep(1.0, 2.5, far) * (1.0 - smoothstep(2.8, 4.2, p.y - feet));
}

// Asked only at a pixel that would be cut or rimmed.
bool CMKeptWhole(float3 p)
{
    int n = (int)min(_CMKeepWholeCount, 16.0);
    for (int i = 0; i < n; i++)
    {
        float2 d = p.xz - _CMKeepWhole[i].xy;
        if (dot(d, d) < _CMKeepWhole[i].z * _CMKeepWhole[i].z) return true;
    }
    return false;
}

// Below 0: not drawn. Else how far outside the nearest window's edge the point is (u at the body), at most 1. behind: how far past the
// body the cut still reaches (the outline's far shell would show as a dark disc behind him; 0 for everything else).
float CMFadeWindows(float3 p, float isBody, float behind, float owner)
{
    float edge = 1.0;
    if (_CMFadeVolCount < 0.5 && _CMFadeLens.w <= 0.0) return edge;
    if (_CMFadeLens.w > 0.0 && !CMFadeInSelf(p))
    {
        float3 dl = p - _CMFadeLens.xyz;
        if (dot(dl, dl) < _CMFadeLens.w * _CMFadeLens.w) return -1.0;
    }
    if (isBody > 0.5) return edge;
    bool owned = owner > 1.5 || owner < -0.5;
    int n = (int)min(_CMFadeVolCount, 8.0);
    for (int i = 0; i < n; i++)
    {
        float4 v = _CMFadeVol[i], y = _CMFadeVolY[i];
        if (y.w > 0.5)
        {
            if (!owned || abs(owner - v.w) > 0.5) continue;
            float2 d = p.xz - v.xy;
            if (dot(d, d) < v.z * v.z && p.y >= y.x && p.y <= y.y && CMAboveGround(p) > y.z) return -1.0;
            continue;
        }
        if (p.y < y.y || (v.w > 0.5 && owner > -0.5)) continue;
        float3 a = _WorldSpaceCameraPos, s = float3(v.x, y.x, v.y) - a;
        float far = length(s);
        float t = dot(p - a, s) / max(far * far, 1e-4);
        if (t <= 0.0 || (1.0 - t) * far < 0.55 - behind) continue;
        float out1 = length(a + s * t - p) / t - v.z;   // measured at the body: the same circle on the screen at any depth
        if (out1 >= edge) continue;
        if (CMAboveGround(p) < y.z || CMKeptWhole(p)) continue;
        edge = out1;
    }
    return edge;
}

// The low views' line of sight: the same clean cut, a tube to the followed fighter. True = not drawn.
bool CMFadeLine(float3 p)
{
    if (_CMFadeCam.w < 0.5) return false;
    if (_CMFadeKeep.w > 0.0 && distance(p, _CMFadeKeep.xyz) < _CMFadeKeep.w) return false;
    float3 a = _CMFadeCam.xyz, s = _CMFadeTarget.xyz - a;
    float t = dot(p - a, s) / max(dot(s, s), 1e-4);
    if (t <= 0.02 || t >= 0.85) return false;
    float amount = saturate((_CMFadeTarget.w - length(a + s * t - p)) / (_CMFadeTarget.w * 0.5)) * 0.8;   // ViewCull.FadeAmount
    return amount > 0.4 && p.y > _CMFadeTarget.y - 1.2 && CMAboveGround(p) > 0.6 && !CMKeptWhole(p);                          // ViewCull.CutFrom
}

void CMFadeVolumesClip(float3 p, float4 positionCS, float isBody, float owner)
{
    clip(CMFadeWindows(p, isBody, 0.0, owner));
}

#endif
