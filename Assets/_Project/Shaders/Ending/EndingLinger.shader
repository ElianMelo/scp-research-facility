// The last moments of what the operator sees, one over the other (Ending): eyes that have been burnt out see nothing for as long as it
// is there, and something of it for some time after it has gone.
//   _Last  what there was a frame ago.   _Keep  how much of that stays.
Shader "SCP/Ending/Linger"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Now", 2D) = "black" {}
        [NoScaleOffset] _Last ("Before", 2D) = "black" {}
        _Keep ("Stays", Range(0, 1)) = 0.9
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Last); SAMPLER(sampler_Last);
            float4 _MainTex_TexelSize;
            float _Keep;
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 frag(Varyings i) : SV_Target
            {
                half3 now = 0.0;
                // It is a good deal larger than what it goes into.
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) now += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(x, y) * 3.2 * _MainTex_TexelSize.xy).rgb;
                return half4(lerp(now / 9.0, SAMPLE_TEXTURE2D(_Last, sampler_Last, i.uv).rgb, _Keep), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
