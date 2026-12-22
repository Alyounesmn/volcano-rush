// Volcano Rush - ULTRA look of the 4 heroes (Built-in render pipeline, used on High and Ultra quality).
// Physically based (metal, roughness) like Unity's Standard shader, plus:
//  * ambient occlusion baked in the vertex colour alpha (CharacterUpgrader),
//  * a fine material grain (3D noise on the rest position stored in uv3: it does not swim when the hero moves),
//  * a rim light tinted per hero (Knight steel blue, Witch violet, Jester gold, Werewolf fiery red),
//  * a soft "sheen" for cloth and fur, a pulsing glow for gems,
//  * a simple sky/ground reflection for metals (the island has no reflection probe near the heroes).
// Kept in Resources so that Shader.Find always finds it in the build.
Shader "Volcano/CharacterUltra"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _Metallic ("Metallic", Range(0,1)) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0.4
        _AOStrength ("Baked AO", Range(0,1)) = 1
        _DetailStrength ("Grain", Range(0,0.4)) = 0.06
        _DetailScale ("Grain scale", Float) = 55
        _Sheen ("Cloth sheen", Range(0,1)) = 0
        _RimColor ("Rim colour", Color) = (0.6,0.8,1,1)
        _RimStrength ("Rim strength", Range(0,2)) = 0.35
        _RimPower ("Rim power", Range(0.5,8)) = 3.5
        _EmissionColor ("Glow", Color) = (0,0,0,1)
        _EmissionPulse ("Glow pulse", Range(0,1)) = 0
        _EnvMix ("Sky reflection", Range(0,1)) = 0.4
        _EnvTop ("Sky colour", Color) = (0.95,0.97,1,1)
        _EnvBottom ("Ground colour", Color) = (0.22,0.16,0.12,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300

        CGPROGRAM
        #pragma surface surf CharUltra fullforwardshadows addshadow vertex:vert exclude_path:deferred exclude_path:prepass nolightmap nodynlightmap nodirlightmap
        #pragma target 3.0
        #include "UnityPBSLighting.cginc"

        fixed4 _Color;
        half _Metallic, _Glossiness, _AOStrength, _DetailStrength, _DetailScale, _Sheen;
        fixed4 _RimColor;
        half _RimStrength, _RimPower;
        fixed4 _EmissionColor;
        half _EmissionPulse, _EnvMix;
        fixed4 _EnvTop, _EnvBottom;
        half _CharTerminatorOff;      // global, tests only: 1 = old shadows (Shader.SetGlobalFloat)

        struct Input
        {
            float4 color : COLOR;
            float3 viewDir;
            float3 worldNormal;
            float3 rest;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.rest = v.texcoord3.xyz;
        }

        float hash13 (float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.zyx + 31.32);
            return frac((p.x + p.y) * p.z);
        }

        float vnoise (float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            float a = lerp(lerp(hash13(i), hash13(i + float3(1,0,0)), f.x), lerp(hash13(i + float3(0,1,0)), hash13(i + float3(1,1,0)), f.x), f.y);
            float b = lerp(lerp(hash13(i + float3(0,0,1)), hash13(i + float3(1,0,1)), f.x), lerp(hash13(i + float3(0,1,1)), hash13(i + float3(1,1,1)), f.x), f.y);
            return lerp(a, b, f.z);
        }

        inline half4 LightingCharUltra (SurfaceOutputStandard s, half3 viewDir, UnityGI gi)
        {
            return LightingStandard(s, viewDir, gi);
        }

        inline void LightingCharUltra_GI (SurfaceOutputStandard s, UnityGIInput data, inout UnityGI gi)
        {
            // Shadow terminator fix: the shadow map sees the flat facets, the shading uses smoothed normals, so the
            // facets turned slightly away from the sun got hard dark bands. Near the terminator (small N.L) the
            // shadow fades out (the light there is weak anyway); where the surface faces the sun, shadows of rocks,
            // trees or the hero's own arm are kept.
            half ndl = saturate(dot(s.Normal, data.light.dir));
            data.atten = lerp(data.atten, lerp(1.0, data.atten, smoothstep(0.08, 0.45, ndl)), 1.0 - _CharTerminatorOff);
            LightingStandard_GI(s, data, gi);
            half3 r = reflect(-data.worldViewDir, s.Normal);
            half3 env = lerp(_EnvBottom.rgb, _EnvTop.rgb, smoothstep(-0.35, 0.55, r.y));
            env += _EnvTop.rgb * 0.55 * pow(saturate(1.0 - abs(r.y - 0.12) * 3.5), 6.0);   // bright horizon line
            half rough = 1.0 - s.Smoothness;
            env *= lerp(1.0, 0.45, rough);
            gi.indirect.specular = lerp(gi.indirect.specular, env * s.Occlusion, _EnvMix);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.rest * _DetailScale;
            float n = vnoise(p) * 0.65 + vnoise(p * 2.7 + 7.1) * 0.35;      // 0..1
            half grain = (n - 0.5) * 2.0 * _DetailStrength;
            half ao = lerp(1.0, IN.color.a, _AOStrength);
            half3 albedo = _Color.rgb * (1.0 + grain);
            o.Albedo = albedo * lerp(1.0, ao, 0.55);          // the baked AO also darkens the direct light a bit
            o.Metallic = _Metallic;
            o.Smoothness = saturate(_Glossiness + grain * 1.2);
            o.Occlusion = ao;
            half3 v = normalize(IN.viewDir);
            half3 nw = normalize(IN.worldNormal);
            half fres = 1.0 - saturate(dot(v, nw));
            half rim = pow(fres, _RimPower);
            half pulse = 1.0 + _EmissionPulse * sin(_Time.y * 3.2);
            o.Emission = _RimColor.rgb * rim * _RimStrength * ao
                       + albedo * pow(fres, 2.0) * _Sheen * 0.45 * ao
                       + _EmissionColor.rgb * pulse;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
