// Night sky for the 3D city: dark overhead, glowing with city light at the horizon, a few stars and a moon.
// Drawn first, on a sphere around the camera, behind everything.
Shader "Bubba/StageSky"
{
    Properties
    {
        _Zenith ("Overhead", Color) = (0.02,0.025,0.06,1)
        _Horizon ("Horizon glow", Color) = (0.3,0.2,0.24,1)
        _Below ("Below the horizon", Color) = (0.12,0.1,0.14,1)
        _MoonDir ("Moon direction", Vector) = (-0.34,0.18,0.92,0)
        _Moon ("Moon and stars (0 to hide)", Float) = 1
        _Clouds ("Storm clouds", Float) = 0
        _Stars ("Stars", Float) = 1
        _MoonSize ("Moon size (cosine of its radius)", Float) = 0.99975
        _MoonColor ("Moon or sun colour", Color) = (0.95,0.93,0.85,1)
        _CloudColor ("Cloud colour", Color) = (0.3,0.34,0.38,1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Pass
        {
            ZWrite Off Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Zenith, _Horizon, _Below, _CloudColor; float4 _MoonDir; float _Moon, _Clouds, _Stars, _MoonSize; fixed4 _MoonColor;
            float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                float a = frac(sin(dot(i, float2(127.1, 311.7))) * 43758.5453), b = frac(sin(dot(i + float2(1, 0), float2(127.1, 311.7))) * 43758.5453);
                float c = frac(sin(dot(i + float2(0, 1), float2(127.1, 311.7))) * 43758.5453), d = frac(sin(dot(i + float2(1, 1), float2(127.1, 311.7))) * 43758.5453);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y); }
            float fbm(float2 p) { return noise(p) * 0.5 + noise(p * 2.03 + 7) * 0.27 + noise(p * 4.1 + 3) * 0.15 + noise(p * 8.3 + 11) * 0.08; }
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }
            float hash(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                float3 c = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(up * 2.6), 0.55));
                c = lerp(c, _Below.rgb, saturate(-d.y * 6.0));
                // Stars, faint through the city glow.
                float3 cell = floor(d * 260.0);
                float s = hash(cell);
                c += step(0.9975, s) * saturate((up - 0.12) * 4.0) * 0.55 * frac(s * 91.7) * _Moon * _Stars;
                // Moon with a soft halo.
                float m = dot(d, normalize(_MoonDir.xyz));
                c += (smoothstep(_MoonSize, _MoonSize + (1.0 - _MoonSize) * 0.36, m) * _MoonColor.rgb + pow(saturate(m), 900.0) * float3(0.12, 0.115, 0.14) + pow(saturate(m), 60.0) * _MoonColor.rgb * 0.08) * _Moon;
                // Storm clouds rolling slowly overhead, flattened toward the horizon.
                if (_Clouds > 0)
                {
                    float2 cp = d.xz / (d.y + 0.12) * 1.6 + float2(_Time.y * 0.015, _Time.y * 0.006);
                    float cl = smoothstep(0.35, 0.75, fbm(cp));
                    float lit = fbm(cp * 1.7 + 5);
                    c = lerp(c, _CloudColor.rgb * (0.6 + 0.6 * lit), cl * saturate(d.y * 5 + 0.3) * _Clouds);
                }
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
