Shader "SproutPop/Garden"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 color : TEXCOORD0;
            };

            Varyings vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR)
            {
                Varyings output;
                VertexPositionInputs input = GetVertexPositionInputs(position);
                output.position = input.positionCS;
                half3 n = TransformObjectToWorldNormal(normal);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half light = saturate(dot(n, half3(-0.4, 0.8, -0.44)) * 0.5 + 0.5);
                half rim = 1 - saturate(dot(n, view));
                half3 tint = lerp(half3(.39, .34, .53), half3(1.14, 1.12, 1.04), light);
                output.color = color.rgb * (tint + rim * rim * .16);
                return output;
            }
            half4 frag(Varyings input) : SV_Target { return half4(input.color, 1); }
            ENDHLSL
        }
    }
}