Shader "SproutPop/Evening"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Output { float4 position : SV_POSITION; float2 skyUV : TEXCOORD0; };
            Output vert(float3 position : POSITION)
            {
                Output output;
                output.position = TransformObjectToHClip(position);
                output.skyUV = position.xy * 8;
                return output;
            }
            half4 frag(Output input) : SV_Target
            {
                float2 p = input.skyUV;
                half3 sky = lerp(half3(.19,.53,.5), half3(.016,.027,.13), smoothstep(.065,.39,p.y));
                float2 moon = p - float2(.13,.235);
                sky += half3(.95,.78,.4) * (1 - smoothstep(.034,.035,length(moon)));
                sky += half3(.3,.22,.13) * saturate(1 - length(moon)*8);
                float hill = .097 + .038*sin(p.x*20) + .018*cos(p.x*37);
                if (p.y < hill) sky = half3(.035,.226,.244);
                if (p.y < .064 + .054*cos(p.x*22+.5)) sky = half3(.017,.134,.156);
                if (p.y < .035 + .049*sin(p.x*28-1))
                    sky = lerp(half3(.008,.038,.064), half3(.026,.21,.18),smoothstep(-.38,.18,p.y));
                float2 cell = p*19;
                float2 seed = floor(cell);
                float random = frac(52.982 * frac(dot(seed, float2(.06711,.00584))));
                float2 offset = frac(cell) - .18 - .64*frac(float2(12.236,5.32)*random);
                float dist = length(offset);
                if (random > .71)
                    sky += half3(.95,.92,.5) * (.6+.35*sin(random*77+_Time.y*2))
                        * (1-smoothstep(.014,.04,dist) + .16*saturate(1-dist*4));
                float shadow = length((p+float2(0,.113))*float2(5.2,19));
                sky *= .55 + .45*smoothstep(.6,1.12,shadow);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}