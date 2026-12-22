// Volcano Rush - light colour grading (one full-screen pass, ~0.3 ms on an integrated GPU).
// Filmic tone curve (ACES fit) so bright grass/sand are not "fluo", a little less saturation,
// warm tint and a soft vignette. Used by VolcanoPostFX.cs on Medium quality and above.
Shader "Hidden/VolcanoRush/ColorGrade"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Exposure;     // brightness before the tone curve
            float _Saturation;   // 1 = unchanged, <1 = less colourful
            float _Vignette;     // darkening of the corners
            float _Contrast;     // 1 = unchanged, >1 = punchier
            float3 _Tint;        // colour multiplier (slightly warm)

            // Krzysztof Narkowicz's ACES filmic curve fit (public domain).
            float3 ACESFilm(float3 x)
            {
                return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
            }

            fixed4 frag (v2f_img i) : SV_Target
            {
                float4 src = tex2D(_MainTex, i.uv);
                float3 c = src.rgb * _Exposure * _Tint;            // project uses Linear colour space
                float lum = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = lerp(lum.xxx, c, _Saturation);
                c = ACESFilm(c);
                c = 0.18 * pow(max(c, 1e-4) / 0.18, _Contrast);   // contrast around mid grey
                float2 d = i.uv - 0.5;
                c *= saturate(1.0 - dot(d, d) * _Vignette * 2.0);
                return float4(saturate(c), src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
