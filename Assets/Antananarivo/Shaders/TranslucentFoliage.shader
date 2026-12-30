Shader "Antananarivo/Translucent Foliage"
{
    Properties
    {
        _BaseColor ("Leaf color", Color) = (0.12, 0.25, 0.105, 1)
        _Translucency ("Backlight transmission", Range(0, 2)) = 0.65
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Translucency;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float4 shadowCoord : TEXCOORD2;
            };
            Varyings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = position.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(position.positionWS);
                output.shadowCoord = GetShadowCoord(position);
                return output;
            }
            half4 frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                Light sun = GetMainLight(input.shadowCoord);
                float3 normal = normalize(input.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float diffuse = saturate(dot(normal, sun.direction));
                float backlight = pow(saturate(dot(-normalize(input.viewDirWS), sun.direction)), 2.0) * _Translucency;
                float3 lighting = 0.26 + sun.color * (diffuse * 0.72 + backlight) * sun.shadowAttenuation;
                return half4(_BaseColor.rgb * lighting, 1.0);
            }
            ENDHLSL
        }
    }
}
