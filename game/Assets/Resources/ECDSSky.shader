// Cielo procedural barato para el remake: degradado horizonte -> cénit con
// halo solar. Los domos de cielo de los bundles usan shaders GLES3 que el
// player Linux no compila y se desactivan, así que el cielo se genera aquí.
Shader "ECDS/Sky"
{
    Properties
    {
        _Horizon ("Horizonte", Color) = (0.72, 0.80, 0.88, 1)
        _Zenith ("Cenit", Color) = (0.28, 0.48, 0.78, 1)
        _SunColor ("Color del sol", Color) = (1.0, 0.95, 0.82, 1)
        _SunDir ("Dirección del sol", Vector) = (0.35, 0.62, 0.70, 0)
        _SunPower ("Tamaño del halo", Range(1, 64)) = 12
        _Cloudiness ("Nubosidad", Range(0, 1)) = 0.1
        _CloudOffset ("Desplazamiento de nubes", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Horizon;
            fixed4 _Zenith;
            fixed4 _SunColor;
            float4 _SunDir;
            float _SunPower;
            float _Cloudiness;
            float _CloudOffset;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = saturate(dir.y);
                // Degradado con más peso cerca del horizonte.
                fixed3 col = lerp(_Horizon.rgb, _Zenith.rgb, pow(h, 0.65));

                float2 cloudUv = dir.xz / max(0.35, dir.y + 0.65);
                cloudUv.x += _CloudOffset;
                float cloudA = sin(cloudUv.x * 2.4 + sin(cloudUv.y * 1.7)) *
                               sin(cloudUv.y * 2.8 + cos(cloudUv.x * 1.3));
                float cloudB = sin(cloudUv.x * 5.3 - cloudUv.y * 2.1) *
                               cos(cloudUv.y * 4.7 + cloudUv.x * 1.9);
                float cloudNoise = cloudA * 0.65 + cloudB * 0.35;
                float clouds = smoothstep(0.05, 0.62, cloudNoise) *
                               _Cloudiness * (1.0 - h * 0.42);
                col = lerp(col, fixed3(0.82, 0.86, 0.90), clouds);

                // Halo solar suave + disco.
                float3 sunDir = normalize(_SunDir.xyz);
                float d = saturate(dot(dir, sunDir));
                col += _SunColor.rgb * pow(d, _SunPower) * 0.55;
                col += _SunColor.rgb * pow(d, 1200.0) * 1.2;

                return fixed4(col, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
