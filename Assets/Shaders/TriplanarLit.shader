Shader "Custom/URP/TriplanarLit"
{
    Properties
    {
        [Header(Base)]
        _BaseColor("Color Tint", Color) = (1,1,1,1)
        _BaseMap("Albedo (Triplanar)", 2D) = "white" {}

        [Header(Normal)]
        _NormalMap("Normal Map (Triplanar)", 2D) = "bump" {}
        _NormalStrength("Normal Strength", Range(0,2)) = 1

        [Header(Metallic Smoothness)]
        _MetallicMap("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Metallic("Metallic", Range(0,1)) = 1
        _Smoothness("Smoothness", Range(0,1)) = 0.5

        [Header(Height)]
        _HeightMap("Height Map (Triplanar, Grayscale)", 2D) = "grey" {}
        // 0 = blend solo por normal geometrico. Mayor a 0 = el height map afila las transiciones entre proyecciones
        _HeightBlendSharpness("Height Blend Sharpness", Range(0,1)) = 0

        [Header(Occlusion)]
        _OcclusionMap("Occlusion (R)", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0,1)) = 1

        [Header(Triplanar Mapping)]
        _Tiling("Tiling", Float) = 1
        _BlendSharpness("Triplanar Blend Sharpness", Range(1,32)) = 4
        [Toggle(_TRIPLANAR_WORLD_SPACE)] _UseWorldSpace("Usar espacio de mundo (en vez de espacio de objeto)", Float) = 0

        [Header(Shadows)]
        [Toggle(_RECEIVE_SHADOWS_OFF)] _ReceiveShadowsOff("Ignorar sombras recibidas", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap);    SAMPLER(sampler_NormalMap);
        TEXTURE2D(_MetallicMap);  SAMPLER(sampler_MetallicMap);
        TEXTURE2D(_HeightMap);    SAMPLER(sampler_HeightMap);
        TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _NormalStrength;
            half _Metallic;
            half _Smoothness;
            half _HeightBlendSharpness;
            half _OcclusionStrength;
            float _Tiling;
            float _BlendSharpness;
        CBUFFER_END
        ENDHLSL

        // ---------------------------------------------------------------
        // FORWARD LIT
        // ---------------------------------------------------------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local _TRIPLANAR_WORLD_SPACE
            #pragma shader_feature_local_fragment _RECEIVE_SHADOWS_OFF

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS  : POSITION;
                float3 normalOS    : NORMAL;
                float2 lightmapUV  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 positionOS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 normalOS    : TEXCOORD3;
                float2 lightmapUV  : TEXCOORD4;
                half3  vertexSH    : TEXCOORD5;
                half   fogFactor   : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = normInputs.normalWS;
                output.normalOS = input.normalOS;

                OUTPUT_LIGHTMAP_UV(input.lightmapUV, unity_LightmapST, output.lightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);

                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);

                return output;
            }

            // Pesos de blend triplanar a partir de la normal (geometrica), afilados por potencia
            half3 GetTriplanarBlend(half3 n)
            {
                half3 blend = pow(abs(n), _BlendSharpness);
                return blend / max(blend.x + blend.y + blend.z, 1e-5h);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // --- Espacio de mapeo: objeto (por defecto) o mundo ---
            #if defined(_TRIPLANAR_WORLD_SPACE)
                float3 p = input.positionWS * _Tiling;
                half3 n = normalize(input.normalWS);
            #else
                float3 p = input.positionOS * _Tiling;
                half3 n = normalize(input.normalOS);
            #endif

                half3 blend = GetTriplanarBlend(n);

                // UVs por proyeccion, con correccion de espejo en caras opuestas
                float2 uvX = p.zy * float2(n.x < 0 ? -1 : 1, 1);
                float2 uvY = p.xz * float2(n.y < 0 ? -1 : 1, 1);
                float2 uvZ = p.xy * float2(n.z < 0 ? -1 : 1, 1);

                // --- Height map: se usa para afilar el blend segun el detalle de la superficie ---
                half hX = SAMPLE_TEXTURE2D(_HeightMap, sampler_HeightMap, uvX).r;
                half hY = SAMPLE_TEXTURE2D(_HeightMap, sampler_HeightMap, uvY).r;
                half hZ = SAMPLE_TEXTURE2D(_HeightMap, sampler_HeightMap, uvZ).r;

                if (_HeightBlendSharpness > 0.001h)
                {
                    half3 h = half3(hX, hY, hZ) + blend * 8.0h;
                    half maxH = max(h.x, max(h.y, h.z)) - _HeightBlendSharpness * 4.0h;
                    half3 hb = max(h - maxH, 0.0h);
                    blend = hb / max(hb.x + hb.y + hb.z, 1e-5h);
                }

                // --- Albedo ---
                half4 albedoX = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX);
                half4 albedoY = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY);
                half4 albedoZ = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ);
                half4 albedo = albedoX * blend.x + albedoY * blend.y + albedoZ * blend.z;
                albedo *= _BaseColor;

                // --- Normal (whiteout blend triplanar) ---
                half3 tNormalX = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvX), _NormalStrength);
                half3 tNormalY = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvY), _NormalStrength);
                half3 tNormalZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvZ), _NormalStrength);

                tNormalX = half3(tNormalX.xy + n.zy, abs(tNormalX.z) * n.x);
                tNormalY = half3(tNormalY.xy + n.xz, abs(tNormalY.z) * n.y);
                tNormalZ = half3(tNormalZ.xy + n.xy, abs(tNormalZ.z) * n.z);

                half3 blendedNormal = normalize(
                    tNormalX.zyx * blend.x +
                    tNormalY.xzy * blend.y +
                    tNormalZ.xyz * blend.z
                );

            #if defined(_TRIPLANAR_WORLD_SPACE)
                half3 finalNormalWS = blendedNormal;
            #else
                half3 finalNormalWS = TransformObjectToWorldNormal(blendedNormal);
            #endif

                // --- Metallic / Smoothness ---
                half4 metX = SAMPLE_TEXTURE2D(_MetallicMap, sampler_MetallicMap, uvX);
                half4 metY = SAMPLE_TEXTURE2D(_MetallicMap, sampler_MetallicMap, uvY);
                half4 metZ = SAMPLE_TEXTURE2D(_MetallicMap, sampler_MetallicMap, uvZ);
                half4 metallicSample = metX * blend.x + metY * blend.y + metZ * blend.z;
                half metallic = metallicSample.r * _Metallic;
                half smoothness = metallicSample.a * _Smoothness;

                // --- Occlusion ---
                half occX = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uvX).r;
                half occY = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uvY).r;
                half occZ = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uvZ).r;
                half occSample = occX * blend.x + occY * blend.y + occZ * blend.z;
                half occlusion = lerp(1.0h, occSample, _OcclusionStrength);

                // --- Input / Surface data para el modelo de iluminacion de URP ---
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalize(finalNormalWS);
                inputData.viewDirectionWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                inputData.fogCoord = input.fogFactor;
                inputData.vertexLighting = half3(0, 0, 0);
                inputData.bakedGI = SAMPLE_GI(input.lightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = half4(1, 1, 1, 1);

            #if defined(_RECEIVE_SHADOWS_OFF)
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #else
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo.rgb;
                surfaceData.metallic = metallic;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1); // no se usa: ya calculamos normalWS a mano
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.occlusion = occlusion;
                surfaceData.alpha = 1.0h;
                surfaceData.clearCoatMask = 0.0h;
                surfaceData.clearCoatSmoothness = 0.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------
        // SHADOW CASTER
        // ---------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            float4 GetShadowPositionHClip(Attributes input)
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));

            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
            #endif

                return positionCS;
            }

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = GetShadowPositionHClip(input);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------
        // DEPTH ONLY
        // ---------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------
        // DEPTH NORMALS (usa la normal geometrica, no la de detalle triplanar)
        // ---------------------------------------------------------------
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }

            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
