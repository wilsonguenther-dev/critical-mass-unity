#ifndef CM_OWN_NEAR_INCLUDED
#define CM_OWN_NEAR_INCLUDED
// PlayerOnTop.cs: from above the player's own fighter is laid nearer to the lens, over those who stand close before him. The same place on the
// screen, another depth. Whoever draws his renderers and looks at the depth uses this one function with the same length: the body, its line, the
// depth passes (CMToonCommon.hlsl) and the shape that shows him behind a tree (CMCameraSeeThrough.shader), which else takes his own body for cover.
float4 CMOwnNear(float4 positionCS, float3 positionWS, float nearer)
{
    if (nearer == 0.0) return positionCS;
    float4 nearCS = TransformWorldToHClip(positionWS + normalize(GetCameraPositionWS() - positionWS) * nearer);
    positionCS.z = nearCS.z / nearCS.w * positionCS.w;
    return positionCS;
}
#endif
