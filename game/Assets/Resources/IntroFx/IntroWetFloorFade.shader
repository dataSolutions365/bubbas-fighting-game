// Rain-soaked stone for the intro's night arena: stone tiles, puddles (texture alpha = wetness),
// raindrop ripples, and a mirror image of the scene (a planar reflection from IntroRainArena).
Shader "Hidden/Bubba/IntroWetFloorFade"
{
    Properties
    {
        _MainTex ("Stone (A = wet)", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ReflTex ("Reflection", 2D) = "black" {}
        _ReflStrength ("Reflection strength", Float) = 1
        _EmissionMap ("Glow", 2D) = "black" {}
        _EmissionColor ("Glow colour", Color) = (0,0,0,0)
        _Fade ("Fade radius from, to", Vector) = (100,101,0,0)
        _Gloss ("Wet gloss (smoothness of puddles)", Range(0,1)) = 0.95
        _EnvLight ("Sky light and sky reflections", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" }
        CGPROGRAM
        #pragma surface surf Standard alpha:fade
        #pragma target 3.5
        sampler2D _MainTex, _BumpMap, _ReflTex, _EmissionMap;
        float4 _EmissionColor, _Fade;
        float4 _Color;
        float _ReflStrength, _RainTime, _Gloss, _EnvLight;

        struct Input { float2 uv_MainTex; float4 screenPos; float3 viewDir; float3 worldPos; };

        float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

        // Rings spreading from where raindrops land.
        float2 Ripples(float2 p, float t)
        {
            float2 cell = floor(p), n = 0;
            [unroll] for (int y = -1; y <= 1; y++)
            [unroll] for (int x = -1; x <= 1; x++)
            {
                float2 c = cell + float2(x, y);
                float h = Hash(c);
                float2 centre = c + 0.5 + (float2(Hash(c + 17.3), Hash(c + 41.9)) - 0.5) * 0.7;
                float phase = frac(t * 1.3 + h);
                float2 d = p - centre;
                float dist = length(d), r = phase * 0.55;
                float ring = sin(saturate(1 - abs(dist - r) / 0.07) * 3.14159) * (1 - phase);
                n += d / (dist + 1e-4) * ring;
            }
            return n;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float4 c = tex2D(_MainTex, IN.uv_MainTex);
            float wet = c.a;
            float3 nrm = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            nrm = normalize(lerp(nrm, float3(0, 0, 1), wet * 0.85));
            float2 rip = Ripples(IN.worldPos.xz * 2.6, _RainTime) + Ripples(IN.worldPos.xz * 3.7 + 11.0, _RainTime * 1.17) * 0.7;
            nrm = normalize(nrm + float3(rip * (0.12 + 0.3 * wet), 0));
            o.Normal = nrm;
            o.Albedo = c.rgb * _Color.rgb * (1 - wet * 0.55);
            o.Smoothness = lerp(0.3, _Gloss, wet);
            o.Occlusion = _EnvLight; // below 1 the sky's glare off the wet ground dims (a low camera saw it as a white sheet)
            o.Metallic = 0;
            float2 suv = IN.screenPos.xy / max(IN.screenPos.w, 1e-4) + nrm.xy * 0.035;
            float3 refl = tex2D(_ReflTex, suv).rgb;
            float fres = 0.04 + 0.96 * pow(1 - saturate(dot(normalize(IN.viewDir), nrm)), 5);
            o.Emission = refl * _ReflStrength * lerp(0.3, 1, wet) * lerp(0.35, 1, fres) + tex2D(_EmissionMap, IN.uv_MainTex).rgb * _EmissionColor.rgb;
            o.Alpha = 1 - smoothstep(_Fade.x, _Fade.y, length(IN.worldPos.xz));
        }
        ENDCG
    }
    FallBack "Diffuse"
}
