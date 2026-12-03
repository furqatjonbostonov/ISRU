Shader "Hidden/MarsCrispPostFX"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Sharpen ("Sharpen", Range(0, 1.5)) = 0.78
        _Contrast ("Contrast", Range(0.8, 1.35)) = 1.07
        _Saturation ("Saturation", Range(0.8, 1.4)) = 1.10
        _Exposure ("Exposure", Range(0.7, 1.4)) = 1.05
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Sharpen;
            float _Contrast;
            float _Saturation;
            float _Exposure;

            float3 SoftHighlightRolloff(float3 x)
            {
                // Preserve crisp midtones cleanly; compress bright HDR highlights smoothly without washing out colors
                float3 knee = max(x - 0.85, 0.0);
                float3 compressed = 0.85 + (knee / (1.0 + knee * 1.15)) * 0.22;
                return min(x, compressed);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 tx = _MainTex_TexelSize.xy;

                float3 c  = tex2D(_MainTex, uv).rgb;
                float3 n  = tex2D(_MainTex, uv + float2( 0.0,  tx.y)).rgb;
                float3 s  = tex2D(_MainTex, uv + float2( 0.0, -tx.y)).rgb;
                float3 e  = tex2D(_MainTex, uv + float2( tx.x,  0.0)).rgb;
                float3 w  = tex2D(_MainTex, uv + float2(-tx.x,  0.0)).rgb;
                float3 ne = tex2D(_MainTex, uv + float2( tx.x,  tx.y)).rgb;
                float3 nw = tex2D(_MainTex, uv + float2(-tx.x,  tx.y)).rgb;
                float3 se = tex2D(_MainTex, uv + float2( tx.x, -tx.y)).rgb;
                float3 sw = tex2D(_MainTex, uv + float2(-tx.x, -tx.y)).rgb;

                // 8-tap isotropic Contrast Adaptive Sharpening (CAS) for razor-sharp 3D edges & textures
                float3 minNb = min(c, min(min(n, s), min(e, w)));
                float3 maxNb = max(c, max(max(n, s), max(e, w)));
                float3 minAll = min(minNb, min(min(ne, nw), min(se, sw)));
                float3 maxAll = max(maxNb, max(max(ne, nw), max(se, sw)));
                float3 amp = saturate(min(minAll, 2.0 - maxAll) / max(maxAll, 0.0001));
                float3 weight = -amp * (0.125 * _Sharpen);

                float3 diagAvg = (ne + nw + se + sw) * 0.25;
                float3 ring = (n + s + e + w + diagAvg * 2.0) / 6.0;
                float3 sharp = (c + ring * (weight * 4.0)) / (1.0 + 4.0 * weight);
                sharp = clamp(sharp, minAll * 0.92, maxAll * 1.08);

                // Exposure & HDR highlight rolloff in working space
                sharp *= _Exposure;
                sharp = SoftHighlightRolloff(sharp);

                // Perceptual micro-contrast & vibrance boost around true sRGB mid-grey
                #ifndef UNITY_COLORSPACE_GAMMA
                    float3 perc = LinearToGammaSpace(max(sharp, 0.0));
                #else
                    float3 perc = sharp;
                #endif

                perc = saturate((perc - 0.5) * _Contrast + 0.5);
                float lum = dot(perc, float3(0.2126, 0.7152, 0.0722));
                perc = saturate(lerp(float3(lum, lum, lum), perc, _Saturation));

                #ifndef UNITY_COLORSPACE_GAMMA
                    float3 outCol = GammaToLinearSpace(perc);
                #else
                    float3 outCol = perc;
                #endif

                return fixed4(outCol, 1.0);
            }
            ENDCG
        }
    }
}
