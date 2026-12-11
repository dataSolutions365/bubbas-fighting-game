// A soft band of mist along the horizon, in front of the picture, so the 3D floor melts into the painted one.
Shader "Bubba/StageHaze"
{
    Properties
    {
        _Color ("Mist", Color) = (0.5,0.5,0.6,0.5)
        _Horizon ("Horizon (0 bottom, 1 top)", Float) = 0.5
        _Width ("Band height", Float) = 0.12
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; float _Horizon, _Width;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float d = (i.uv.y - _Horizon) / _Width;
                // Thicker below the horizon, where the floors meet.
                float a = d < 0 ? exp(-d * d * 0.35) : exp(-d * d * 1.6);
                return fixed4(_Color.rgb, _Color.a * a);
            }
            ENDCG
        }
    }
}
