Shader "CapsuleGame/AntialiasedWorldGrid"
{
    Properties
    {
        _BaseColor("Ground", Color) = (0.12, 0.17, 0.22, 1)
        _LineColor("Grid", Color) = (0.26, 0.33, 0.39, 1)
        _GridSize("Cell size", Float) = 2
        _LineWidth("Line half width", Float) = 0.018
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _LineColor;
                float _GridSize, _LineWidth;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float cell = max(_GridSize, .01);
                float2 pixel = max(fwidth(input.positionWS.xz), .0001);
                float2 d = abs(frac(input.positionWS.xz / cell + .5) - .5) * cell;
                float2 coverage = 1 - smoothstep(_LineWidth - pixel * .5, _LineWidth + pixel * .5, d);
                float fade = saturate((cell / max(pixel.x, pixel.y) - 2) * .2);
                float gridCoverage = max(coverage.x, coverage.y) * fade;
                half3 color = lerp(_BaseColor.rgb, _LineColor.rgb, gridCoverage);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = float4(input.positionCS.xy / _ScaledScreenParams.xy, 0, 1);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half diffuse = saturate(dot(normalize(input.normalWS), sun.direction));
                return half4(color * (.45h + .55h * diffuse * sun.color * sun.shadowAttenuation), 1);
            }
            ENDHLSL
        }
    }
}
