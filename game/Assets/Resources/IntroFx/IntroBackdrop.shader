// A painted backdrop far behind the intro's fighters: unlit, with an exposure control and no fog.
Shader "Hidden/Bubba/IntroBackdrop"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _Exposure ("Exposure", Float) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry-100" "RenderType" = "Opaque" }
        Pass
        {
            ZWrite On Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; float _Exposure; float4 _Tint;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.texcoord, _MainTex); return o; }
            half4 frag(v2f i) : SV_Target { return half4(tex2D(_MainTex, i.uv).rgb * _Tint.rgb * _Exposure, 1); }
            ENDCG
        }
    }
}
