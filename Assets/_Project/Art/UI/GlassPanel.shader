Shader "Mosaic/UI/Glass Panel"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Radius ("Corner radius (px)", Range(0, 24)) = 12
        _Blur ("Blur diameter (px)", Range(0, 20)) = 10
        _Rim ("Edge highlight", Range(0, 0.3)) = 0.13
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Radius, _Blur, _Rim;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(float4 pos : POSITION, float2 uv : TEXCOORD0, half4 tint : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(pos.xyz);
                o.uv = uv;
                o.color = tint;
                return o;
            }

            // The overlay canvas is full resolution even when the world uses render scale.
            half3 Backdrop(float2 uv)
            {
                float2 d = 0.5 * _Blur / _ScreenParams.xy;
                float2 dx = float2(d.x, 0);
                float2 dy = float2(0, d.y);
                half3 c = 4 * SampleSceneColor(uv);
                c += 2 * (SampleSceneColor(uv + dx) + SampleSceneColor(uv - dx)
                        + SampleSceneColor(uv + dy) + SampleSceneColor(uv - dy));
                c += SampleSceneColor(uv + dx + dy) + SampleSceneColor(uv + dx - dy)
                   + SampleSceneColor(uv - dx + dy) + SampleSceneColor(uv - dx - dy);
                return c * (1.0 / 16.0);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Plain Image quads provide 0..1 UVs even when the layout resizes.
                float2 size = rcp(max(fwidth(i.uv), 0.00001));
                float radius = min(_Radius, 0.5 * min(size.x, size.y));
                float2 q = (abs(i.uv - 0.5) - 0.5) * size + radius;
                float edge = length(max(q, 0)) + min(max(q.x, q.y), 0) - radius;
                half coverage = saturate(0.5 - edge);
                half rim = saturate(1.5 + edge) * _Rim;
                half3 color = i.color.rgb;
                half opacity = i.color.a;

                // A missing camera texture (e.g. editor preview) leaves a tinted panel.
                if (_CameraOpaqueTexture_TexelSize.z > 1 && _Blur > 0)
                {
                    half3 scene = Backdrop(i.positionCS.xy / _ScreenParams.xy);
                    #if defined(UNITY_COLORSPACE_GAMMA)
                        color = lerp(scene, color, opacity);
                    #else
                        // Approximate perceptual blending so a bright floor doesn't wash out labels.
                        color = lerp(sqrt(max(scene, 0)), sqrt(color), opacity);
                        color *= color;
                    #endif
                    opacity = 1;
                }
                color = lerp(color, half3(1, 1, 1), rim);
                return half4(color, coverage * opacity);
            }
            ENDHLSL
        }
    }
    Fallback "UI/Default"
}
