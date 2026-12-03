Shader "Custom/WatcherStaticNoise"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _GrainPixelSize ("Grain Pixel Size", Range(1.0, 4.0)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Default"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _GrainPixelSize;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float intensity = saturate(input.color.a);
                if (intensity <= 0.001) discard;

                // Fine per-pixel photographic image grain (no scanlines or CRT blocks)
                float2 pixelCell = floor(input.positionCS.xy / max(1.0, _GrainPixelSize));
                float frameSeed = floor(_Time.y * 30.0) * 0.137;

                float n1 = Hash21(pixelCell + frameSeed);
                float n2 = Hash21(pixelCell * 1.13 - frameSeed * 1.7 + 19.7);
                float centered = (n1 + n2) - 1.0;

                float strength = abs(centered);
                half3 grainRgb = centered >= 0.0 ? half3(0.85, 0.85, 0.85) : half3(0.0, 0.0, 0.0);
                half3 finalRgb = grainRgb * input.color.rgb;
                float finalAlpha = saturate(strength * intensity);

                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
