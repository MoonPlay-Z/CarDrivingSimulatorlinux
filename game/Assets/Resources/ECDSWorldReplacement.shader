// Shader de reemplazo para el mundo de los AssetBundles de Android.
//
// Los shaders originales son GLES3 y el player Linux no los compila (todo
// magenta). Además, la escena viene con *static batching* cocido en el bundle:
// al cambiar el material de un renderer batcheado el cambio no se aplica. La
// única capa que cubre SIEMPRE el resultado (también lo batcheado y lo que
// aparece por LOD/streaming) es el shader de reemplazo de cámara.
//
// Un solo subshader (SetReplacementShader con etiqueta vacía usa el primero) que:
//   - lee la textura y el color del material original (PNG ya asignado),
//   - respeta el canal alfa: recorta hojas/rejas y mezcla cristales,
//   - recibe luz direccional + ambiente y niebla.
Shader "ECDS/WorldReplacement"
{
    Properties
    {
        _MainTex ("Textura", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _BlendTex ("Máscara de mezcla", 2D) = "black" {}
        _Decals ("Marcas de calzada", 2D) = "white" {}
        _HasDecals ("Tiene marcas", Float) = 0
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Intensidad normal", Range(0,2)) = 1
        _HasNormalMap ("Usar normal", Float) = 0
        _RoughnessMap ("Rugosidad", 2D) = "white" {}
        _HasRoughnessMap ("Usar rugosidad", Float) = 0
        _RColor ("Capa roja", Color) = (1,1,1,1)
        _GColor ("Capa verde", Color) = (1,1,1,1)
        _BColor ("Capa azul", Color) = (1,1,1,1)
        _Cull ("Modo de caras", Float) = 2
        _ZWrite ("Escribir profundidad", Float) = 1
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.35
        _UseCutout ("Usar recorte alfa", Float) = 0
        _UseColorMask ("Usar máscara de color", Float) = 0
        _WheelSpecular ("Brillo metálico de rueda", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100
        // Mezcla siempre activa: los materiales opacos devuelven alfa 1 y se
        // comportan como opacos; los cristales (alfa < 1) se mezclan de verdad.
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite [_ZWrite]
        Cull [_Cull]

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _BlendTex;
            float4 _BlendTex_ST;
            sampler2D _Decals;
            float4 _Decals_ST;
            sampler2D _BumpMap;
            float4 _BumpMap_ST;
            sampler2D _RoughnessMap;
            float4 _RoughnessMap_ST;
            fixed4 _Color;
            fixed4 _RColor;
            fixed4 _GColor;
            fixed4 _BColor;
            float _HasDecals;
            float _BumpScale;
            float _HasNormalMap;
            float _HasRoughnessMap;
            float _UseCutout;
            float _UseColorMask;
            float _WheelSpecular;
            float _ECDSWeather;
            fixed _Cutoff;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wn : TEXCOORD1;
                fixed4 color : COLOR;
                float2 blendUv : TEXCOORD2;
                float2 decalsUv : TEXCOORD3;
                UNITY_FOG_COORDS(4)
                float3 worldPos : TEXCOORD5;
                float4 worldTangent : TEXCOORD6;
                float4 pbrUv : TEXCOORD7;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.blendUv = TRANSFORM_TEX(v.uv, _BlendTex);
                o.decalsUv = TRANSFORM_TEX(v.uv, _Decals);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 tangent = UnityObjectToWorldDir(v.tangent.xyz);
                if (dot(tangent, tangent) < 0.0001)
                    tangent = abs(o.wn.y) < 0.99
                        ? cross(float3(0, 1, 0), o.wn)
                        : cross(float3(1, 0, 0), o.wn);
                o.worldTangent = float4(normalize(tangent),
                                        (v.tangent.w < 0 ? -1 : 1) *
                                        unity_WorldTransformParams.w);
                o.pbrUv.xy = TRANSFORM_TEX(v.uv, _BumpMap);
                o.pbrUv.zw = TRANSFORM_TEX(v.uv, _RoughnessMap);
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed hasVertexColor = step(0.0001, dot(i.color.rgb, i.color.rgb));
                fixed4 vertexTint = lerp(fixed4(1, 1, 1, 1), i.color, hasVertexColor);
                fixed4 mainTex = tex2D(_MainTex, i.uv);
                fixed4 c = mainTex * _Color * vertexTint;
                float3 n = normalize(i.wn);
                if (_HasNormalMap > 0.5)
                {
                    float3 tangent = normalize(i.worldTangent.xyz);
                    float3 bitangent = normalize(cross(n, tangent) * i.worldTangent.w);
                    float3 tangentNormal = tex2D(_BumpMap, i.pbrUv.xy).xyz * 2.0 - 1.0;
                    tangentNormal.xy *= _BumpScale;
                    tangentNormal.z = sqrt(saturate(1.0 - dot(tangentNormal.xy, tangentNormal.xy)));
                    n = normalize(tangent * tangentNormal.x +
                                  bitangent * tangentNormal.y + n * tangentNormal.z);
                }

                if (_UseColorMask > 0.5)
                {
                    c.rgb = (mainTex.r * _RColor.rgb +
                             mainTex.g * _GColor.rgb +
                             mainTex.b * _BColor.rgb) * vertexTint.rgb;
                    c.a = mainTex.a * _Color.a * vertexTint.a;
                    float3 wheelNormal = normalize(i.wn);
                    float3 lightDir = normalize(_WorldSpaceLightPos0.xyz);
                    float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                    float3 halfDir = normalize(lightDir + viewDir);
                    float rimSpecular = pow(saturate(dot(wheelNormal, halfDir)), 16.0);
                    c.rgb += rimSpecular * mainTex.g * _WheelSpecular;
                }

                fixed3 blend = tex2D(_BlendTex, i.blendUv).rgb;
                float blendTotal = blend.r + blend.g + blend.b;
                if (blendTotal > 0.01)
                {
                    blend /= blendTotal;
                    fixed3 tint = _RColor.rgb * blend.r +
                                  _GColor.rgb * blend.g +
                                  _BColor.rgb * blend.b;
                    c.rgb *= tint;
                    float wet = saturate(_ECDSWeather) *
                                saturate(blendTotal);
                    c.rgb = lerp(c.rgb, c.rgb * 0.68 + 0.035, wet * 0.55);
                    float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                    float3 halfDir = normalize(normalize(_WorldSpaceLightPos0.xyz) + viewDir);
                    c.rgb += pow(saturate(dot(n, halfDir)), 48.0) * wet * 0.18;
                    if (_HasDecals > 0.5)
                    {
                        fixed4 decals = tex2D(_Decals, i.decalsUv);
                        c.rgb = lerp(c.rgb, decals.rgb, saturate(decals.a));
                    }
                }

                // Solo las máscaras de vegetación y rejas usan alpha-test. En las
                // texturas opacas, el alfa del atlas puede contener datos auxiliares.
                if (_UseCutout > 0.5)
                {
                    clip(c.a - _Cutoff);
                    c.a = 1.0;
                }
                else if (_Color.a > 0.99)
                {
                    c.a = 1.0;
                }
                else
                    clip(c.a - 0.001);

                float ndl = saturate(dot(n, normalize(_WorldSpaceLightPos0.xyz)));
                fixed3 ambient = max(UNITY_LIGHTMODEL_AMBIENT.rgb, fixed3(0.30, 0.32, 0.36));
                c.rgb *= ambient + _LightColor0.rgb * ndl;
                if (_HasRoughnessMap > 0.5)
                {
                    float roughness = saturate(tex2D(_RoughnessMap, i.pbrUv.zw).r);
                    float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                    float3 halfDir = normalize(normalize(_WorldSpaceLightPos0.xyz) + viewDir);
                    float specular = pow(saturate(dot(n, halfDir)), lerp(96.0, 8.0, roughness)) *
                                     (1.0 - roughness) * 0.12;
                    c.rgb += _LightColor0.rgb * specular * ndl;
                }
                c.rgb = min(c.rgb, 1.0);

                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }

    Fallback "Legacy Shaders/Diffuse"
}
