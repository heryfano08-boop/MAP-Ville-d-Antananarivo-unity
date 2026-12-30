Shader "Antananarivo/Volumetric Shafts"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/Blit.hlsl"

            float4 _SunPosition;
            float _ShaftIntensity;
            float _ShaftDensity;
            float _ShaftDecay;
            float _SkyThreshold;
            float _SampleWeight;

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half3 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                float2 stepVector = (uv - _SunPosition.xy) * (_ShaftDensity / 16.0);
                float2 sampleUv = uv;
                float illuminationDecay = 1.0;
                float3 shafts = 0.0;
                [unroll]
                for (int i = 0; i < 16; i++)
                {
                    sampleUv -= stepVector;
                    float depth = SampleSceneDepth(sampleUv);
                    float sky = smoothstep(_SkyThreshold, 1.0, Linear01Depth(depth, _ZBufferParams));
                    float3 sampleColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, sampleUv).rgb;
                    float brightness = max(max(sampleColor.r, sampleColor.g), sampleColor.b);
                    float sunMask = saturate((brightness - _SkyThreshold) * 3.0);
                    shafts += sampleColor * (sunMask * sky * illuminationDecay * _SampleWeight);
                    illuminationDecay *= _ShaftDecay;
                }
                return half4(scene + shafts * _ShaftIntensity, 1.0);
            }
            ENDHLSL
        }
    }
}
