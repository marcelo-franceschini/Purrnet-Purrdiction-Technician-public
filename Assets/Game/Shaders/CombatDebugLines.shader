Shader "CapsuleGame/CombatDebugLines"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; float4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float4 color : COLOR; };
            V Vert(A a) { V o; o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.color=a.color;return o; }
            half4 Frag(V v) : SV_Target { return v.color; }
            ENDHLSL
        }
    }
}
