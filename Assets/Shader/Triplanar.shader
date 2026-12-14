// ============================================================
//  TRIPLANAR SHADER — Unity Built-In Render Pipeline
// ============================================================
//  La textura se proyecta desde los 3 ejes del mundo (X, Y, Z)
//  y se mezcla según la normal de la superficie.
//  Resultado: sin stretching sin importar la escala del objeto.
//
//  Propiedades:
//    · Texture        → la textura que se repite
//    · Texture Scale  → qué tan grande aparece (mundo, no UV)
//    · Blend Sharpness → qué tan dura es la transición entre ejes
//    · Color          → tinte multiplicativo
//    · Metallic       → PBR metallic
//    · Smoothness     → PBR smoothness
// ============================================================

Shader "Custom/Triplanar"
{
    Properties
    {
        _MainTex        ("Texture",          2D)            = "white" {}
        _TextureScale   ("Texture Scale",    Float)         = 1.0
        _BlendSharpness ("Blend Sharpness",  Range(1, 16))  = 4.0
        _Color          ("Color Tint",       Color)         = (1, 1, 1, 1)
        _Metallic       ("Metallic",         Range(0, 1))   = 0.0
        _Glossiness     ("Smoothness",       Range(0, 1))   = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM

        // Surface shader estándar con sombras completas (recibe Y proyecta)
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        float     _TextureScale;
        float     _BlendSharpness;
        fixed4    _Color;
        half      _Metallic;
        half      _Glossiness;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            // ── 1. Calcular pesos de mezcla ──────────────────────────────────
            float3 blend = pow(abs(IN.worldNormal), _BlendSharpness);
            blend /= blend.x + blend.y + blend.z;

            // ── 2. Posición en espacio mundo escalada ────────────────────────
            float3 pos = IN.worldPos / _TextureScale;

            // ── 3. Signo de la normal ────────────────────────────────────────
            // Esto es el fix del problema de orientación:
            // En las caras negativas (-X, -Z) la proyección sale espejada
            // porque estamos usando las mismas UVs que en las caras positivas.
            // Multiplicar una componente de la UV por el signo de la normal
            // "voltea" el eje correcto en cada cara para que siempre apunte igual.
            float3 s = sign(IN.worldNormal);

            // ── 4. UVs corregidas por orientación de normal ──────────────────
            //  Eje X (caras izq/der) → proyectar YZ, flip en Z según signo X
            float2 uvX = float2(pos.z * s.x, pos.y);

            //  Eje Y (suelo/techo)   → proyectar XZ, flip en X según signo Y
            float2 uvY = float2(pos.x * s.y, pos.z);

            //  Eje Z (front/back)    → proyectar XY, flip en X según signo Z (negado)
            float2 uvZ = float2(pos.x * -s.z, pos.y);

            // ── 5. Muestrear la textura desde los 3 ejes ────────────────────
            fixed4 texX = tex2D(_MainTex, uvX);
            fixed4 texY = tex2D(_MainTex, uvY);
            fixed4 texZ = tex2D(_MainTex, uvZ);

            // ── 6. Mezclar según pesos ───────────────────────────────────────
            fixed4 col = texX * blend.x
                       + texY * blend.y
                       + texZ * blend.z;

            // ── 7. Salida ────────────────────────────────────────────────────
            o.Albedo     = col.rgb * _Color.rgb;
            o.Metallic   = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha      = col.a * _Color.a;
        }

        ENDCG
    }

    // Fallback para plataformas que no soporten el shader
    FallBack "Diffuse"
}
