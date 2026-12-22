// What an anomaly does to the operator's own eyes, drawn on a quad just in front of the operator's
// camera: SCP-939's amnestic breath (milky wisps drifting across the view and a doubled, wobbling
// image as the eyes fail to settle), the pocket dimension's rot (a brown murk closing in), and the
// dark closing in from the edges. Layers, composited premultiplied over the frame:
//   ghost  the scene (opaque texture) offset and wobbling, laid over itself: double vision.
//   haze   panning noise wisps in _HazeColor.
//   dark   a vignette that closes towards the centre, and a full blackout.
Shader "SCP/Anomaly/ScreenHaze"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _Haze ("Haze", Range(0, 1)) = 0
        _HazeColor ("Haze colour", Color) = (0.62, 0.68, 0.64, 1)
        _Double ("Double vision", Range(0, 1)) = 0
        _Dark ("Vignette", Range(0, 1)) = 0
        _Black ("Blackout", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ScreenHaze"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "../VFX/VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Haze, _Double, _Dark, _Black;
                half4 _HazeColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 screenPos : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                // Drawn over the whole view whatever the quad's size or place: its uv is the screen.
                // (_ProjectionParams.x is -1 when the camera renders flipped into a texture.)
                o.positionCS = float4(input.uv.x * 2.0 - 1.0, (input.uv.y * 2.0 - 1.0) * _ProjectionParams.x, 0.5, 1.0);
                o.uv = input.uv;
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float t = _Time.y;
                half3 c = 0;
                half a = 0;

                // Double vision: the eyes drift apart and back.
                if (_Double > 0.001)
                {
                    float2 drift = float2(sin(t * 0.71) + sin(t * 1.93) * 0.35, cos(t * 0.53) * 0.6) * 0.016 * _Double;
                    half3 ghost = SampleSceneColor(saturate(screenUV + drift));
                    half ga = 0.5 * _Double;
                    c = ghost * ga;
                    a = ga;
                }

                // Wisps of breath, thicker towards the edges of the view.
                if (_Haze > 0.001)
                {
                    float2 uv = i.uv * float2(1.6, 0.9);
                    // Soft banks of it, rolling through each other, with only a hint of thread in them.
                    float2 roll = DistortionVector(uv, float4(0.22, 0.22, 0.011, -0.017), 0.9) * 0.16;
                    half bank = NoiseLayer(uv + roll, float4(0.34, 0.42, 0.021, 0.013), half4(1, 0, 0, 0), 1.7);
                    half puff = NoiseLayer(uv - roll * 0.7, float4(0.8, 0.95, -0.034, 0.022), half4(0, 1, 0, 0), 3.1);
                    half thread = NoiseLayer(uv + roll * 1.6, float4(0.7, 0.8, -0.02, 0.03), half4(0, 0, 0, 1), 2.3);
                    half wisps = smoothstep(0.18, 0.95, bank * 0.62 + puff * 0.38) * (0.88 + thread * 0.22);
                    float2 centred = i.uv * 2.0 - 1.0;
                    half edge = saturate(dot(centred, centred) * 0.85 + 0.12);
                    half ha = saturate(_Haze * (wisps * 1.4 - 0.1) * edge);
                    c = c * (1.0 - ha) + _HazeColor.rgb * ha;
                    a = a + ha * (1.0 - a);
                }

                // Dark closing in.
                float2 v = i.uv * 2.0 - 1.0;
                half vignette = saturate(length(v * float2(0.85, 1.0)) * 1.1 - (1.0 - _Dark) * 0.9);
                half da = saturate(vignette * _Dark * 1.4 + _Black);
                c *= 1.0 - da;
                a = a + da * (1.0 - a);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
