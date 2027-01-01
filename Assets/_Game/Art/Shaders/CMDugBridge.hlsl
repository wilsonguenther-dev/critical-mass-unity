// The bridge squares that are dug out or mended (Runtime/View/DugBridges.cs). Scenery only (sway or grain copies): the deck's slice of
// a cut square is not drawn, so the hole is there on the frame of the dig, whatever model the bridge is. Its edge wanders board by
// board. _CMDugTex: one texel a cell, 0 whole, else the deck's height + 16. _CMDugInfo: x width, y height, z squares cut (0 = no work).
#ifndef CM_DUG_BRIDGE_INCLUDED
#define CM_DUG_BRIDGE_INCLUDED

Texture2D<float> _CMDugTex;
float4 _CMDugInfo;

float CMDugTooth(float along, float salt)
{
    return (frac(sin(floor(along * 5.0) * 12.9898 + salt) * 43758.5453) - 0.5) * 0.18;
}

void CMDugBridgeClip(float3 p)
{
    if (_CMDugInfo.z < 0.5) return;
    float2 c = float2(p.x, -p.z);
    c += float2(CMDugTooth(c.y, 1.7), CMDugTooth(c.x, 5.3));
    if (c.x < 0.0 || c.y < 0.0 || c.x >= _CMDugInfo.x || c.y >= _CMDugInfo.y) return;
    float deck = _CMDugTex.Load(int3((int2)c, 0));
    if (deck < 0.5) return;
    float y = p.y - (deck - 16.0);
    clip(y > -0.55 && y < 0.14 ? -1.0 : 1.0);
}

#endif
