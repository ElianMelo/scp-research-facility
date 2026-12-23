// Somebody on the walls of the control room who isn't in it (WallFigure, the script): their shadow, as a
// lamp behind the operator would throw it; what a flash has left of them on the paint; or their body, leaning
// on the wall from the other side, with the wall stretched over it (the film, blurred, is its height). The figure is
// filmed black on white from where that lamp stands; a full-screen quad in front of the operator's camera
// finds the point of the room behind each pixel and looks up what the lamp would see there (projection). So
// it lies on the real room: it bends in the corners, breaks over a cabinet and stretches along the floor, and
// it stays where it is when the head turns. It lies over whatever has been drawn there, the melt included: it
// takes light away and puts its own lamp's down, so that a shadow can be told on a wall that was dark already.
// What is spared by the melt is spared here too.
Shader "SCP/Anomaly/WallFigure"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _Dark ("What is left in the shadow", Range(0, 1)) = 0.05
        _Pool ("The light round it", Color) = (0.4, 0.3, 0.21, 1)
        _Flash ("Bleached by the flash", Color) = (0.55, 0.58, 0.5, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WallFigure"
            Tags { "LightMode" = "UniversalForward" }
            Blend One SrcAlpha, Zero One
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            #include "../VFX/VfxCore.hlsl"

            half4 _Pool, _Flash;
            half _Dark;
            TEXTURE2D(_WallFilm); SAMPLER(sampler_WallFilm);
            float4x4 _WallTo;    // from the world to the film
            float4 _WallLamp;    // the lamp; w: how far from it the one stands who is in its way (m)
            float4 _WallShade;   // x: how much of it there is, y: how wide the lamp is (m), z: how far it has come, w: the age of a print (-1: a shadow, -2: a body)
            float _WallTan;      // of half the film's angle
            float4 _WallOut;     // out of the wall a body leans on; w: how much of it the film covers (m)
            float4 _WallFrom;    // towards what lights it

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = ScreenQuad(i.uv);
                return o;
            }

            /// How much of the lamp is hidden: the film, blurred over a disc.
            half Hidden(float2 at, float radius)
            {
                float lod = max(0.0, log2(radius * 512.0 * 0.62));
                half sum = 0;
                [unroll] for (int k = 0; k < 14; k++)
                {
                    float r = sqrt((k + 0.5) / 14.0) * radius, a = k * 2.399963;
                    sum += SAMPLE_TEXTURE2D_LOD(_WallFilm, sampler_WallFilm, at + r * float2(cos(a), sin(a)), lod).g;
                }
                return 1.0 - sum / 14.0;
            }

            half Shape(float2 at, half lod) { return 1.0 - SAMPLE_TEXTURE2D_LOD(_WallFilm, sampler_WallFilm, at, lod).g; }
            /// How far the wall stands out over a body: it hangs between what is highest in it.
            half Stretched(float2 at) { return Shape(at, 2.4) * 0.3 + Shape(at, 3.6) * 0.36 + Shape(at, 4.8) * 0.4; }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw;
                float3 p = ScenePosition(screen, raw);
                if (IsSky(raw)) discard;
                float4 clip = mul(_WallTo, float4(p, 1));
                if (clip.w <= 0.01) discard;
                float2 ndc = clip.xy / clip.w;
                if (dot(ndc, ndc) > 1.0) discard;
                half3 normal = SceneNormal(screen, p);
                // What the wall is like there, without how brightly it is lit.
                half3 still = SampleSceneColor(screen);
                half3 own = saturate(still / (Luma(still) + 0.03)) * (0.72 + 0.28 * smoothstep(0.0, 0.12, Luma(still)));

                if (_WallShade.w < -1.5)
                {
                    half square = smoothstep(0.5, 0.8, dot(normal, _WallOut.xyz)) * smoothstep(1.0, 0.8, length(ndc));
                    float2 at = ndc * 0.5 + 0.5;
                    float3 across, along;
                    float2 uv = PlanarMetres(p, normal, across, along);
                    const float e = 0.009;
                    float2 g = float2(Stretched(at + float2(e, 0)) - Stretched(at - float2(e, 0)), Stretched(at + float2(0, e)) - Stretched(at - float2(0, e))) / (2.0 * e * _WallOut.w);
                    half high = Stretched(at), much = _WallShade.x * square;
                    // Drawn tight, it creases between the hands and the head.
                    float2 folded = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv * float2(2.3, 0.9), 1.0).rg - 0.5;
                    half tight = saturate(Shape(at, 5.0) * 1.8) * (1.0 - Shape(at, 2.4));
                    float3 right = cross(_WallOut.xyz, float3(0, 1, 0));
                    float3 up = (right * g.x + float3(0, 1, 0) * g.y) * 0.1 + (right * folded.x * 2.0 + float3(0, 1, 0) * folded.y) * tight * 0.5;
                    half3 bent = normalize(_WallOut.xyz - up * much);
                    half lit = saturate(dot(bent, _WallFrom.xyz)) / max(dot(_WallOut.xyz, _WallFrom.xyz), 0.2);
                    half sheen = pow(saturate(dot(bent, normalize(_WallFrom.xyz + normalize(_WorldSpaceCameraPos - p)))), 26.0) * saturate(high * 2.0);
                    // Round it the wall is drawn in, and dark.
                    half hollow = saturate(Shape(at, 5.4) * 1.7 - high * 1.3);
                    half keep = clamp(lit, 0.16, 1.0) * (1.0 - 0.45 * hollow * much);
                    half3 raised = own * _Pool.rgb * (saturate(lit - 1.0) * 2.2 + saturate(high * 1.4) * 0.12 + sheen * 0.7);
                    return half4(raised * much, lerp(1.0, keep, much));
                }

                float3 to = _WallLamp.xyz - p;
                float metres = length(to), behind = metres - _WallLamp.w;
                half faces = smoothstep(0.02, 0.3, dot(normal, to / metres)) * smoothstep(0.0, 0.12, behind);
                // Through a window it is lost in the hall.
                faces *= smoothstep(2.6, 1.7, behind);
                if (faces <= 0.002) discard;

                float2 at = ndc * 0.5 + 0.5;
                float3 across, along;
                float2 uv = PlanarMetres(p, normal, across, along);
                half4 grain = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv * 0.55 + 0.2, 0);
                half pool = smoothstep(1.0, 0.25, length(ndc)) * faces;
                // The further behind them the wall is, the softer.
                float wide = _WallShade.y * behind / metres / _WallTan * 0.5;
                half keeps = 1.0;
                half3 lamp;
                if (_WallShade.w < 0.0)
                {
                    half shade = Hidden(at, max(wide, 0.004));
                    // It soaks into the wall as it comes, and drains out of it, in patches.
                    half soaked = smoothstep(0.0, 0.35, _WallShade.z * 1.35 - grain.r * 0.75 - (1.0 - shade) * 0.25);
                    shade *= soaked * faces;
                    lamp = _Pool.rgb * own * (pool * _WallShade.z * _WallShade.x * (1.0 - shade));
                    keeps = lerp(1.0, _Dark, shade * _WallShade.x);
                }
                else
                {
                    // Bleached all round, and black where somebody stood in front of the paint. The bleaching goes first.
                    half age = _WallShade.w;
                    half core = Hidden(at, 0.008), halo = Hidden(at, 0.05);
                    half4 mottle = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv * 1.7, 0);
                    half kept = smoothstep(age * 1.25 - 0.35, age * 1.25 - 0.05, mottle.r * 0.75 + core * 0.3);
                    half burnt = core * kept * (0.72 + 0.4 * mottle.g) * faces;
                    half bleached = pool * (1.0 - smoothstep(0.0, 0.7, age)) * (0.55 + 0.6 * grain.g);
                    half rim = saturate(halo - core) * (1.0 - age);
                    lamp = _Flash.rgb * own * (saturate(bleached + rim * 0.8 * faces) * _WallShade.x * (1.0 - saturate(burnt)));
                    keeps = lerp(1.0, _Dark, saturate(burnt) * _WallShade.x * 0.96);
                }
                return half4(lamp, keeps);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
