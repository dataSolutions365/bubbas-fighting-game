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
            fixed4 _Zenith, _Horizon, _Below; float4 _MoonDir;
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
                c += step(0.9975, s) * saturate((up - 0.12) * 4.0) * 0.55 * frac(s * 91.7);
                // Moon with a soft halo.
                float m = dot(d, normalize(_MoonDir.xyz));
                c += smoothstep(0.99975, 0.99984, m) * float3(0.95, 0.93, 0.85);
                c += pow(saturate(m), 900.0) * float3(0.12, 0.115, 0.14);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
