Shader "Custom/TriplanarGrassURP"
{
    Properties
    {
        _GrassTex ("Textura pasto", 2D) = "white" {}
        _BaseColor ("Color base", Color) = (1,1,1,1)
        _Saturation ("Saturacion", Range(0,2)) = 1
        _VariationColor ("Color variacion", Color) = (1,1,1,1)
        _VariationStrength ("Fuerza variacion", Range(0,1)) = 0.5
        _VariationScale ("Escala variacion", Float) = 0.05
        _SideTint ("Tinte laterales", Color) = (0.6,0.5,0.4,1)
        _Tiling ("Tiling", Float) = 0.5
        _BlendSharpness ("Nitidez triplanar", Range(1,8)) = 4
        _Smoothness ("Suavidad", Range(0,1)) = 0

        [Toggle(_STOCHASTIC_ON)] _Stochastic ("Tiles aleatorios (rotacion y mezcla)", Float) = 1
        _BlendWidth ("Ancho mezcla", Range(0.01,0.5)) = 0.35
        _RotationSteps ("Pasos rotacion (0=continua, 4=90 grados)", Float) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        // ============================================================
        // PASE PRINCIPAL: iluminacion estandar de URP (PBR)
        // ============================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local _STOCHASTIC_ON

            // Keywords estandar de URP para sombras e iluminacion
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GrassTex);
            SAMPLER(sampler_GrassTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float  _Saturation;
                float4 _VariationColor;
                float  _VariationStrength;
                float  _VariationScale;
                float4 _SideTint;
                float  _Tiling;
                float  _BlendSharpness;
                float  _Smoothness;
                float  _BlendWidth;
                float  _RotationSteps;
            CBUFFER_END

            #define TWO_PI 6.2831853

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 shadowCoord : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
            };

            // ------------------------------------------------------------
            // Hash: un valor por celda, de sus bits salen angulo, offset y espejo
            // ------------------------------------------------------------
            uint Hash2D(uint2 p)
            {
                p = 1103515245U * ((p >> 1U) ^ p.yx);
                uint h = 1103515245U * (p.x ^ (p.y >> 3U));
                return h ^ (h >> 16U);
            }

            uint CellHash(int2 cell, uint seed)
            {
                return Hash2D(asuint(cell) + uint2(seed * 7919u, seed * 104729u));
            }

            #if defined(_STOCHASTIC_ON)

            // Muestra un tile con rotacion, espejo y desplazamiento unicos
            float3 SampleTile(uint h, float2 local, float2 gx, float2 gy)
            {
                float a01 = (float)(h & 255u) * (1.0 / 256.0);
                float steps = _RotationSteps;
                float ang = steps > 0.0 ? floor(a01 * steps) / steps * TWO_PI : a01 * TWO_PI;

                float s, c;
                sincos(ang, s, c);

                float flip = (h & (1u << 24u)) ? -1.0 : 1.0;
                float2 off = float2((h >> 8u) & 255u, (h >> 16u) & 255u) * (1.0 / 256.0);

                float2 q = local - 0.5;
                q.x *= flip;
                q = float2(c * q.x - s * q.y, s * q.x + c * q.y) + 0.5 + off;

                float2 g1 = float2(gx.x * flip, gx.y);
                float2 g2 = float2(gy.x * flip, gy.y);
                float2 dX = float2(c * g1.x - s * g1.y, s * g1.x + c * g1.y);
                float2 dY = float2(c * g2.x - s * g2.y, s * g2.x + c * g2.y);

                return SAMPLE_TEXTURE2D_GRAD(_GrassTex, sampler_GrassTex, q, dX, dY).rgb;
            }

            // Mezcla suave con compensacion de varianza
            float3 TriTile(float2 uv, float2 gx, float2 gy, uint seed, float3 M)
            {
                int2 cell = (int2)floor(uv);
                float2 local = uv - cell;

                float2 dEdge = min(local, 1.0 - local);
                float2 wN = 0.5 * (1.0 - smoothstep(0.0, _BlendWidth, dEdge));

                float3 cC = SampleTile(CellHash(cell, seed), local, gx, gy);

                // Interior de la celda: no hace falta mezclar
                if (wN.x + wN.y <= 0.0)
                    return cC;

                int2 nb = int2(local.x < 0.5 ? -1 : 1, local.y < 0.5 ? -1 : 1);

                float wc  = (1.0 - wN.x) * (1.0 - wN.y);
                float wx  = wN.x * (1.0 - wN.y);
                float wy  = (1.0 - wN.x) * wN.y;
                float wxy = wN.x * wN.y;

                float3 acc = cC * wc;
                float norm2 = wc * wc;

                if (wx > 0.0)
                {
                    float3 cX = SampleTile(CellHash(cell + int2(nb.x, 0), seed), local - float2(nb.x, 0), gx, gy);
                    acc += cX * wx;
                    norm2 += wx * wx;
                }
                if (wy > 0.0)
                {
                    float3 cY = SampleTile(CellHash(cell + int2(0, nb.y), seed), local - float2(0, nb.y), gx, gy);
                    acc += cY * wy;
                    norm2 += wy * wy;
                }
                if (wxy > 0.0)
                {
                    float3 cXY = SampleTile(CellHash(cell + nb, seed), local - float2(nb), gx, gy);
                    acc += cXY * wxy;
                    norm2 += wxy * wxy;
                }

                // sum(w) = 1: M + (sum(w*c) - M) / sqrt(sum(w^2))
                return M + (acc - M) * rsqrt(max(norm2, 1e-4));
            }

            #endif

            // Ruido de valor para variacion de color
            float ValueNoise(float2 p)
            {
                int2 i = (int2)floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                const float INV = 1.0 / 4294967295.0;
                float a = (float)Hash2D(asuint(i))              * INV;
                float b = (float)Hash2D(asuint(i + int2(1, 0))) * INV;
                float c = (float)Hash2D(asuint(i + int2(0, 1))) * INV;
                float d = (float)Hash2D(asuint(i + int2(1, 1))) * INV;

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // ------------------------------------------------------------
            // Vertex: igual que el material Lit de URP
            // ------------------------------------------------------------
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vi = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs ni = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS  = vi.positionCS;
                OUT.positionWS  = vi.positionWS;
                OUT.normalWS    = ni.normalWS;
                OUT.shadowCoord = GetShadowCoord(vi);
                OUT.fogFactor   = ComputeFogFactor(vi.positionCS.z);
                return OUT;
            }

            // ------------------------------------------------------------
            // Fragment: solo calcula el albedo y delega la luz a URP
            // ------------------------------------------------------------
            float4 frag(Varyings i) : SV_Target
            {
                float3 P = i.positionWS;
                float3 N = normalize(i.normalWS);

                // Pesos triplanares
                float3 w = pow(abs(N), _BlendSharpness);
                w /= max(w.x + w.y + w.z, 1e-5);

                float2 uvTop = P.xz * _Tiling;
                float2 uvX   = float2(P.z, P.y) * _Tiling;
                float2 uvZ   = float2(P.x, P.y) * _Tiling;

                float3 tex = 0;

                #if defined(_STOCHASTIC_ON)
                    float2 dTx = ddx(uvTop), dTy = ddy(uvTop);
                    float2 dXx = ddx(uvX),   dXy = ddy(uvX);
                    float2 dZx = ddx(uvZ),   dZy = ddy(uvZ);

                    float3 M = SAMPLE_TEXTURE2D_LOD(_GrassTex, sampler_GrassTex, float2(0, 0), 15).rgb;

                    if (w.y > 0.001) tex += TriTile(uvTop, dTx, dTy, 0u,  M) * w.y;
                    if (w.x > 0.001) tex += TriTile(uvX,   dXx, dXy, 31u, M) * w.x;
                    if (w.z > 0.001) tex += TriTile(uvZ,   dZx, dZy, 57u, M) * w.z;
                #else
                    // Triplanar normal: tres muestras, sin rotacion ni mezcla
                    float3 cTop = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, uvTop).rgb;
                    float3 cX   = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, uvX).rgb;
                    float3 cZ   = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, uvZ).rgb;
                    tex = cTop * w.y + cX * w.x + cZ * w.z;
                #endif

                // Variacion de color a gran escala
                float n = ValueNoise(P.xz * _VariationScale);
                float3 albedo = tex * _BaseColor.rgb
                              * lerp(float3(1, 1, 1), _VariationColor.rgb, n * _VariationStrength);

                // Laterales con tinte terroso
                float topMask = smoothstep(0.3, 0.8, N.y);
                albedo *= lerp(_SideTint.rgb, float3(1, 1, 1), topMask);

                // Saturacion
                float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                albedo = max(lerp(lum.xxx, albedo, _Saturation), 0.0);

                // ---- Iluminacion estandar de URP ----
                SurfaceData surf = (SurfaceData)0;
                surf.albedo     = albedo;
                surf.metallic   = 0.0;
                surf.specular   = 0.0;
                surf.smoothness = _Smoothness;
                surf.normalTS   = float3(0, 0, 1);
                surf.occlusion  = 1.0;
                surf.emission   = 0.0;
                surf.alpha      = 1.0;

                InputData inputData = (InputData)0;
                inputData.positionWS           = P;
                inputData.normalWS             = N;
                inputData.viewDirectionWS      = GetWorldSpaceNormalizeViewDir(P);
                inputData.shadowCoord          = i.shadowCoord;
                inputData.fogCoord             = i.fogFactor;
                inputData.bakedGI              = SampleSH(N);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask           = half4(1, 1, 1, 1);

                float4 col = UniversalFragmentPBR(inputData, surf);
                col.rgb = MixFog(col.rgb, i.fogFactor);
                return col;
            }
            ENDHLSL
        }

        // ============================================================
        // PASE DE SOMBRAS (estandar)
        // ============================================================
       Pass
{
    Name "ShadowCaster"
    Tags { "LightMode" = "ShadowCaster" }

    ZWrite On
    ZTest LEqual
    ColorMask 0
    Cull Back

    HLSLPROGRAM
    #pragma target 3.0
    #pragma vertex ShadowVert
    #pragma fragment ShadowFrag

    #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

    float3 _LightDirection;
    float3 _LightPosition;

    struct ShadowAttributes
    {
        float4 positionOS : POSITION;
        float3 normalOS   : NORMAL;
    };

    struct ShadowVaryings
    {
        float4 positionCS : SV_POSITION;
    };

    ShadowVaryings ShadowVert(ShadowAttributes IN)
    {
        ShadowVaryings OUT;

        float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
        float3 nWS   = TransformObjectToWorldNormal(IN.normalOS);

        #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
            float3 lightDirWS = normalize(_LightPosition - posWS);
        #else
            float3 lightDirWS = _LightDirection;
        #endif

        float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDirWS));

        #if UNITY_REVERSED_Z
            posCS.z = min(posCS.z, posCS.w * UNITY_NEAR_CLIP_VALUE);
        #else
            posCS.z = max(posCS.z, posCS.w * UNITY_NEAR_CLIP_VALUE);
        #endif

        OUT.positionCS = posCS;
        return OUT;
    }

    half4 ShadowFrag(ShadowVaryings IN) : SV_TARGET
    {
        return 0;
    }
    ENDHLSL
}


        // ============================================================
        // PASE DE PROFUNDIDAD (estandar)
        // ============================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthFrag(DepthVaryings IN) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }
    }
}