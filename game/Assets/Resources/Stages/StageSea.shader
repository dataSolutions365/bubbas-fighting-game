// The sea for the Harbor: a grid rolled into waves in the vertex shader (four travelling swells),
// dark in the troughs, lighter and foamy on the crests, the sky showing at a low angle, fog for distance.
Shader "Bubba/StageSea"
{
    Properties
    {
        _Deep ("Deep water", Color) = (0.05,0.09,0.11,1)
        _Crest ("Crest", Color) = (0.2,0.3,0.32,1)
        _Foam ("Foam", Color) = (0.75,0.8,0.82,1)
        _SkyRefl ("Sky reflection", Color) = (0.35,0.42,0.48,1)
        _Height ("Wave height", Float) = 1.2
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Deep, _Crest, _Foam, _SkyRefl; float _Height;
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; float3 nrm : TEXCOORD1; float crest : TEXCOORD2; UNITY_FOG_COORDS(3) };

            // One travelling swell: height and its slope in x and z.
            float3 Swell(float2 p, float2 dir, float len, float amp, float speed)
            {
                float k = 6.2832 / len, ph = dot(p, dir) * k - _Time.y * speed * k;
                return float3(sin(ph) * amp, cos(ph) * amp * k * dir.x, cos(ph) * amp * k * dir.y);
            }

            v2f vert(appdata_base v)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                float2 p = w.xz;
                float3 s = Swell(p, normalize(float2(0.25, -1)), 34, 0.55, 6)
                         + Swell(p, normalize(float2(-0.5, -1)), 21, 0.35, 5)
                         + Swell(p, normalize(float2(0.8, -0.6)), 13, 0.18, 4)
                         + Swell(p, normalize(float2(-0.2, -1)), 7, 0.08, 3);
                s *= _Height;
                // Calmer far out (less detail to see), and only full height away from the dock wall.
                float near = saturate((w.z - 16.0) / 10.0);
                w.y += s.x * near;
                o.crest = saturate(s.x / (1.16 * _Height) * 0.5 + 0.5) * near;
                o.nrm = normalize(float3(-s.y * near, 1, -s.z * near));
                o.wpos = w;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.wpos);
                float3 n = normalize(i.nrm);
                float3 c = lerp(_Deep.rgb, _Crest.rgb, i.crest * i.crest);
                float fres = pow(1 - saturate(dot(n, view)), 4);
                c = lerp(c, _SkyRefl.rgb, fres * 0.7);
                // Streaks of foam on the crests, broken up so they don't look like stripes.
                float broken = frac(sin(dot(floor(i.wpos.xz * 1.3), float2(12.9898, 78.233))) * 43758.5453);
                float foam = smoothstep(0.78, 0.95, i.crest + broken * 0.12);
                c = lerp(c, _Foam.rgb, foam * 0.75);
                fixed4 col = fixed4(c, 1);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
