// An ending that is played again (EndingTape): what stood on the screen, as it was. Only while it is wound does it look like a tape: bands
// that roll through it the way it runs, lines out of step, colours that part, and dropouts.
//   _Next, _Mix  the picture after this one, and how far it is to it (slowed down).
//   _Grain       the noise that was left out of it: 0 none, 1 an eye's, 2 a security camera's (as in EndingSight).
//   _Wind        how fast it is wound, -1 to 1: backwards below 0.   _Clock  real seconds: the game's own stand still.   _Calm  nothing that flashes.
Shader "SCP/Ending/Tape"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "black" {}
        [NoScaleOffset] _Next ("Next Picture", 2D) = "black" {}
        _Mix ("Between Them", Range(0, 1)) = 0
        _Grain ("Grain", Range(0, 2)) = 0
        _Wind ("Wound", Range(-1, 1)) = 0
        _Clock ("Clock", Float) = 0
        _Calm ("Calm", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One Zero
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Next); SAMPLER(sampler_Next);
            float4 _MainTex_TexelSize;
            float _Mix, _Wind, _Clock, _Calm, _Grain;
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half3 Look(float2 uv)
            {
                half3 now = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                return _Mix > 0.001 ? lerp(now, SAMPLE_TEXTURE2D(_Next, sampler_Next, uv).rgb, _Mix) : now;
            }

            half3 Grainy(half3 col, Varyings i)
            {
                if (_Grain < 0.5) return col;
                half luma = dot(col, half3(0.299, 0.587, 0.114));
                if (_Grain < 1.5) return max(col + (Hash(floor(i.positionCS.xy / 1.5) * 0.731 + frac(floor(_Clock * 24.0) * 0.137) * 91.0) - 0.5) * 0.006 * (0.1 + sqrt(saturate(luma))), 0.0);
                float2 grid = float2(360.0 * _MainTex_TexelSize.z / max(1.0, _MainTex_TexelSize.w), 360.0);
                // Past the edge of its bulging lens there is nothing.
                float2 c = i.uv * 2.0 - 1.0, p = c * (1.0 + 0.07 * dot(c, c));
                return max(col + (Hash(floor((p * 0.5 + 0.5) * grid) + floor(_Clock * 15.0) * 7.0) - 0.5) * (0.012 + 0.07 * luma) * saturate(1.15 - 0.55 * dot(c, c)) * step(max(abs(p.x), abs(p.y)), 1.0), 0.0);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float wound = abs(_Wind);
                if (wound < 0.01) return half4(Grainy(Look(i.uv), i), 1.0);

                float2 uv = i.uv;
                float lines = floor(uv.y * 270.0), tick = floor(_Clock * 24.0);
                // Two bands, one narrow and one wide, rolling the way that the tape runs.
                float roll = _Clock * sign(_Wind) * 0.42;
                float a = abs(frac(uv.y + roll) - 0.5) / 0.055, b = abs(frac(uv.y + roll * 0.61 + 0.37) - 0.5) / 0.022;
                float band = saturate(1.0 - a * a) + 0.7 * saturate(1.0 - b * b);
                float calm = 1.0 - 0.75 * _Calm;
                uv.x += (Hash(float2(lines, tick)) - 0.5) * (0.0018 + 0.055 * band * calm) * wound;
                uv.x += 0.012 * band * wound * sin(uv.y * 60.0 + _Clock * 9.0);
                float apart = (0.0012 + 0.006 * band) * wound;
                half3 col = half3(Look(uv + float2(apart, 0.0)).r, Look(uv).g, Look(uv - float2(apart, 0.0)).b);
                half luma = dot(col, half3(0.299, 0.587, 0.114));
                col = lerp(col, luma * half3(0.96, 1.0, 1.02), 0.45 * wound);
                col += band * wound * half3(0.0045, 0.0052, 0.0060);
                // Dropouts: short white dashes along the lines, in the bands and here and there beside them.
                float dash = Hash(float2(floor(uv.x * 46.0 + Hash(float2(lines, tick + 3.0)) * 40.0), lines + tick * 17.0));
                col += step(1.0 - (0.0003 + 0.055 * band) * wound, dash) * (0.012 + 0.10 * pow(Hash(float2(lines, dash)), 3.0)) * calm;
                col *= 1.0 - 0.10 * wound * (0.5 + 0.5 * sin(i.uv.y * 270.0 * 6.28318));
                return half4(Grainy(col, i), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
