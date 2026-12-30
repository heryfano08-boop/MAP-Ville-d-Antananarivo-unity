Shader "Antananarivo/Planar Water"
{
    Properties
    {
        _ReflectionTex ("Planar reflection", 2D) = "black" {}
        _Tint ("Water tint", Color) = (0.32, 0.47, 0.53, 0.88)
        _WaveScale ("Wave scale", Float) = 0.025
        _WaveSpeed ("Wave speed", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _WaveScale;
                float _WaveSpeed;
            CBUFFER_END
            float4x4 _ReflectionVP;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float4 reflectionPosition : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = position.positionCS;
                output.uv = input.uv;
                output.viewDirWS = GetWorldSpaceViewDir(position.positionWS);
                output.reflectionPosition = mul(_ReflectionVP, float4(position.positionWS, 1.0));
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float time = _Time.y * _WaveSpeed;
                float2 wave = float2(
                    sin(input.uv.y * 31.0 + time),
                    cos(input.uv.x * 27.0 - time * 0.83)
                ) * _WaveScale;
                float2 reflectionUV = input.reflectionPosition.xy / max(input.reflectionPosition.w, 0.0001) * 0.5 + 0.5;
                reflectionUV.y = 1.0 - reflectionUV.y;
                half3 reflection = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, reflectionUV + wave).rgb;
                float fresnel = pow(1.0 - saturate(abs(normalize(input.viewDirWS).y)), 4.0);
                half3 color = lerp(_Tint.rgb, reflection, saturate(0.52 + fresnel * 0.48));
                return half4(color, _Tint.a);
            }
            ENDHLSL
        }
    }
}
