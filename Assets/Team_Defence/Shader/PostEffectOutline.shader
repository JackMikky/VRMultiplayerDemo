Shader "PostEffect/Outline"
{
    Properties
    {
        _OutlineColor("Outline Color", Color) = (1, 0, 0, 1)
        _OutlineWidth("Outline Width", Range(0.01, 10.0)) = 2.0
        _EdgeThreshold("Edge Threshold", Range(0.001, 0.5)) = 0.05
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    half4 _OutlineColor;
    float _OutlineWidth;
    float _EdgeThreshold;
    float _BlurSize;

    TEXTURE2D_X(_BlurTex);
    TEXTURE2D_X(_OutlineColorTex);

    half4 BlurDir(float2 uv, float2 dir)
    {
        float2 offset = dir * _BlitTexture_TexelSize.xy * _BlurSize * _OutlineWidth;
        half3 sum = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb * 0.4026;
        sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + offset).rgb * 0.2442;
        sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - offset).rgb * 0.2442;
        sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + offset * 2.0).rgb * 0.0545;
        sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - offset * 2.0).rgb * 0.0545;
        return half4(sum, 1.0);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZTest Always
        ZWrite Off
        Cull Off

        // 0: Mask (used by DrawRenderer, supports XR single pass instanced)
        Pass
        {
            Name "OUTLINE_MASK"

            HLSLPROGRAM
            #pragma vertex vertMask
            #pragma fragment fragMask
            #pragma multi_compile_instancing

            struct MaskAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct MaskVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            MaskVaryings vertMask(MaskAttributes input)
            {
                MaskVaryings output = (MaskVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 fragMask(MaskVaryings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return half4(1, 1, 1, 1);
            }
            ENDHLSL
        }

        // 1: Gaussian blur vertical
        Pass
        {
            Name "GAUSSIAN_BLUR_VERTICAL"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment fragBlurV

            half4 fragBlurV(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return BlurDir(input.texcoord, float2(0.0, 1.0));
            }
            ENDHLSL
        }

        // 2: Gaussian blur horizontal
        Pass
        {
            Name "GAUSSIAN_BLUR_HORIZONTAL"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment fragBlurH

            half4 fragBlurH(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return BlurDir(input.texcoord, float2(1.0, 0.0));
            }
            ENDHLSL
        }

        // 3: Composite
        Pass
        {
            Name "OUTLINE_COMPOSITE"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment fragOutline

            half4 fragOutline(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                half4 blur = SAMPLE_TEXTURE2D_X(_BlurTex, sampler_LinearClamp, uv);
                half4 mask = SAMPLE_TEXTURE2D_X(_OutlineColorTex, sampler_LinearClamp, uv);

                float diff = length(blur.rgb - mask.rgb);
                float edge = step(_EdgeThreshold, diff) * step(0.001, blur.r);

                return lerp(scene, _OutlineColor, edge);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
