// Forgets the depth of everything drawn so far (ScreenFirst.cs): one triangle over the whole picture, after the last of the world and before the
// first of the screen's own pictures. No colour, no reading, nothing thrown away.
Shader "CM/ScreenFirst"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ScreenFirst"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZTest Always
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float4 corner : POSITION) : SV_POSITION { return float4(corner.xy, UNITY_RAW_FAR_CLIP_VALUE, 1.0); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
