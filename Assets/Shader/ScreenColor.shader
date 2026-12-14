Shader "KlarkDev/ScreenColor"
{
    Properties
    {
        _Exposure ("Exposicion", Range(-3, 3)) = 0
        _Brightness ("Brillo", Range(-1, 1)) = 0
        _Contrast ("Contraste", Range(0, 2)) = 1
        _Saturation ("Saturacion", Range(0, 2)) = 1
        _Gamma ("Gamma", Range(0.2, 3)) = 1
        _Hue ("Tono (grados)", Range(-180, 180)) = 0
        _Temperature ("Temperatura", Range(-1, 1)) = 0
        _Tint ("Tinte", Color) = (1, 1, 1, 1)
        _Vignette ("Vineta", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "ScreenColor"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Exposure, _Brightness, _Contrast, _Saturation, _Gamma, _Hue, _Temperature, _Vignette;
            float4 _Tint;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float3 col = source.rgb * exp2(_Exposure);

                col += _Brightness;

                #ifdef UNITY_COLORSPACE_GAMMA
                float middleGray = 0.5;
                #else
                float middleGray = 0.214;
                #endif
                col = (col - middleGray) * _Contrast + middleGray;

                float luma = dot(col, float3(0.2126, 0.7152, 0.0722));
                col = lerp(luma.xxx, col, _Saturation);

                float s, c;
                sincos(radians(_Hue), s, c);
                float3 axis = float3(0.57735, 0.57735, 0.57735);
                col = col * c + cross(axis, col) * s + axis * dot(axis, col) * (1 - c);

                col.r *= 1 + _Temperature * 0.2;
                col.b *= 1 - _Temperature * 0.2;
                col *= _Tint.rgb;

                col = pow(max(col, 0), 1.0 / _Gamma);

                col *= 1 - _Vignette * smoothstep(0.2, 0.75, length(uv - 0.5));

                return half4(col, source.a);
            }
            ENDHLSL
        }
    }
}
