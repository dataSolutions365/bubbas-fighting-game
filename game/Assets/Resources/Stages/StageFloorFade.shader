// The outer ring of a stage floor: lit like the rest, but fading out (vertex alpha) into the painted backdrop.
Shader "Bubba/StageFloorFade"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _EmissionMap ("Glow", 2D) = "black" {}
        _EmissionColor ("Glow colour", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-80" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        CGPROGRAM
        #pragma surface surf Lambert alpha:fade
        sampler2D _MainTex, _EmissionMap; fixed4 _Color, _EmissionColor;
        struct Input { float2 uv_MainTex; float4 color : COLOR; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Emission = tex2D(_EmissionMap, IN.uv_MainTex).rgb * _EmissionColor.rgb;
            o.Alpha = IN.color.a;
        }
        ENDCG
    }
}
