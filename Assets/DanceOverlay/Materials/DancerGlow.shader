Shader "DanceOverlay/DancerGlow"
{
    // Semi-transparent dancer with a Fresnel rim "glow". The rim/emission colour is
    // driven from C# via the _MatchColor property (red = mismatch, green = match),
    // settable per-renderer with a MaterialPropertyBlock.
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.08, 0.08, 0.10, 1)
        _MatchColor ("Match Color", Color) = (0.55, 0.55, 0.2, 1)
        _Alpha ("Body Alpha", Range(0,1)) = 0.40
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.0
        _EmissionStrength ("Emission Strength", Range(0, 6)) = 2.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 viewDirWS   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _MatchColor;
                float  _Alpha;
                float  _RimPower;
                float  _EmissionStrength;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.normalWS = normInputs.normalWS;
                OUT.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float rim = pow(saturate(1.0 - saturate(dot(N, V))), _RimPower);

                float3 glow = _MatchColor.rgb * rim * _EmissionStrength;
                float3 col = _BaseColor.rgb + glow;
                float alpha = saturate(_Alpha + rim);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
