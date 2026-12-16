// The 3D city around the Rooftop arena: buildings, highway, lamps, billboards.
// Each building's own colour comes in as vertex colour. One pass, no real lights (night facades are lit by their own windows), with fog for distance.
// Cheap on phones: a texture read or two per pixel, and the scene's lights never draw it again.
Shader "Bubba/StageCity"
{
    Properties
    {
        _MainTex ("Facade", 2D) = "white" {}
        _GlowTex ("Lit windows", 2D) = "white" {}
        _Tint ("Facade tint", Color) = (1,1,1,1)
        _Glow ("Glow", Color) = (1,1,1,1)
        _Ambient ("Ambient", Color) = (0.2,0.2,0.26,1)
        _Key ("Key light", Color) = (0.25,0.2,0.18,1)
        _KeyDir ("Key light direction", Vector) = (-0.4,0.5,-0.7,0)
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
            sampler2D _MainTex, _GlowTex; float4 _MainTex_ST;
            fixed4 _Tint, _Glow, _Ambient, _Key; float4 _KeyDir;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed3 shade : TEXCOORD1; UNITY_FOG_COORDS(2) fixed4 tint : TEXCOORD3; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.tint = v.color; // rgb: facade colour, a: how bright its lit windows are
                float3 n = UnityObjectToWorldNormal(v.normal);
                float y = mul(unity_ObjectToWorld, v.vertex).y;
                // Darker down toward the street, a little light from the city glow on one side.
                float street = saturate(0.35 + (y + 40.0) / 110.0);
                o.shade = (_Ambient.rgb + _Key.rgb * saturate(dot(n, normalize(_KeyDir.xyz)))) * street;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed3 c = tex2D(_MainTex, i.uv).rgb * _Tint.rgb * i.tint.rgb * i.shade + tex2D(_GlowTex, i.uv).rgb * _Glow.rgb * i.tint.a;
                fixed4 col = fixed4(c, 1);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
