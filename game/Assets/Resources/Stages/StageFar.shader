// The far distance of a 3D arena taken from the creator's painting: the top of the picture on a wide curved band
// far behind the 3D scenery, fading out toward its bottom so the painted foreground never shows.
Shader "Bubba/StageFar"
{
    Properties
    {
        _MainTex ("Painting", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Fade ("Fade: v where it starts showing, v where it is solid", Vector) = (0.55,0.65,0,0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; fixed4 _Tint; float4 _Fade;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Tint;
                float side = saturate(min(i.uv.x, 1 - i.uv.x) * 12.0);
                c.a = smoothstep(_Fade.x, _Fade.y, i.uv.y) * side;
                return c;
            }
            ENDCG
        }
    }
}
