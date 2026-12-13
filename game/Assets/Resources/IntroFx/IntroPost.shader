// The intro film's camera look (IntroPost.cs): camera motion blur, depth of field, bloom,
// filmic tone mapping, a cold-shadow / warm-highlight grade, chromatic aberration, vignette and grain,
// plus ambient occlusion (soft contact shadows in creases and under feet) and anamorphic light streaks.
Shader "Hidden/Bubba/IntroPost"
{
    Properties { _MainTex ("", 2D) = "white" {} }

    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    float _Threshold, _Knee, _BloomIntensity, _Exposure, _Contrast, _Saturation, _Vignette, _Grain, _Seed, _CA;
    float4 _ShadowTint, _HighlightTint;
    float _FocusDist, _FocusRange, _DofRadius;
    float4x4 _InvVP, _PrevVP;
    float _MotionAmount;
    float _AO, _AORadius, _Streak;
    float4 _StreakTint;

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 uvd : TEXCOORD1; float flip : TEXCOORD2; };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        o.uvd = v.texcoord;
        o.flip = 0;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) { o.uvd.y = 1 - o.uvd.y; o.flip = 1; }
        #endif
        return o;
    }

    half3 Box4(float2 uv, float d)
    {
        float4 o = abs(_MainTex_TexelSize.xyxy) * float4(-d, -d, d, d);
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }

    // 0: bloom prefilter (bright parts only, soft knee) while halving the size.
    half4 fragPrefilter(v2f i) : SV_Target
    {
        half3 c = min(Box4(i.uv, 1), 30);
        half br = max(c.r, max(c.g, c.b));
        half soft = clamp(br - _Threshold + _Knee, 0, 2 * _Knee);
        soft = soft * soft / (4 * _Knee + 1e-4);
        half k = max(soft, br - _Threshold) / max(br, 1e-4);
        return half4(c * k, 1);
    }
    // 1: halve again.
    half4 fragDown(v2f i) : SV_Target { return half4(Box4(i.uv, 1), 1); }
    // 2: add the smaller level back on top (drawn with additive blending).
    half4 fragUp(v2f i) : SV_Target { return half4(Box4(i.uv, 0.5), 1); }

    float Coc(float2 uvd)
    {
        float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uvd));
        return saturate(abs(d - _FocusDist) / _FocusRange);
    }

    // 3: depth of field: a disk blur that grows with the distance from the focus plane.
    half4 fragDof(v2f i) : SV_Target
    {
        float c0 = Coc(i.uvd);
        half3 acc = tex2D(_MainTex, i.uv).rgb;
        float wsum = 1;
        float aspect = abs(_MainTex_TexelSize.x / _MainTex_TexelSize.y);
        [unroll] for (int k = 0; k < 40; k++)
        {
            float r = sqrt((k + 0.5) / 40.0);
            float a = k * 2.39996;
            float2 off = float2(cos(a) * aspect, sin(a)) * r * _DofRadius;
            float2 offd = off; if (i.flip > 0.5) offd.y = -offd.y;
            float cs = Coc(i.uvd + offd);
            float w = smoothstep(r - 0.2, r, min(cs, c0));
            acc += tex2D(_MainTex, i.uv + off).rgb * w;
            wsum += w;
        }
        return half4(acc / wsum, 1);
    }

    // 4: camera motion blur: where each pixel was on screen last frame, smeared along the way.
    half4 fragMotion(v2f i) : SV_Target
    {
        float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uvd);
        float4 w = mul(_InvVP, float4(i.uvd * 2 - 1, raw, 1));
        w /= w.w;
        float4 pc = mul(_PrevVP, float4(w.xyz, 1));
        float2 puv = pc.xy / pc.w * 0.5 + 0.5;
        float2 vel = (i.uvd - puv) * _MotionAmount;
        if (i.flip > 0.5) vel.y = -vel.y;
        float len = length(vel);
        if (len > 0.035) vel *= 0.035 / len;
        half3 acc = 0;
        [unroll] for (int k = 0; k < 12; k++) acc += tex2D(_MainTex, i.uv + vel * (k / 11.0 - 0.5)).rgb;
        return half4(acc / 12, 1);
    }

    // 6: ambient occlusion from the depth buffer: darkens creases, corners and the floor round the feet.
    float EyeDepth(float2 uvd) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uvd)); }
    half4 fragAO(v2f i) : SV_Target
    {
        half3 col = tex2D(_MainTex, i.uv).rgb;
        float d0 = EyeDepth(i.uvd);
        if (d0 > 120) return half4(col, 1); // the backdrops: no occlusion
        float aspect = abs(_MainTex_TexelSize.x / _MainTex_TexelSize.y);
        float r = _AORadius / d0; // a fixed size in the world, so smaller far away
        float occ = 0;
        float jitter = frac(sin(dot(i.uv * 4000, float2(12.9898, 78.233))) * 43758.5453) * 6.283;
        [unroll] for (int k = 0; k < 16; k++)
        {
            float rr = sqrt((k + 0.5) / 16.0);
            float a = k * 2.39996 + jitter;
            float2 off = float2(cos(a) * aspect, sin(a)) * rr * r;
            float ds = EyeDepth(i.uvd + off);
            float diff = d0 - ds;                       // > 0: the neighbour is nearer the camera
            occ += saturate(diff / (0.08 + d0 * 0.01)) * saturate(1 - diff / (0.6 + d0 * 0.05)); // range check: no halos
        }
        occ = occ / 16;
        return half4(col * (1 - _AO * occ), 1);
    }

    // 5: bloom on, tone mapping, colour grade, lens effects, grain.
    half4 fragUber(v2f i) : SV_Target
    {
        float2 d = i.uv - 0.5;
        half3 c;
        c.r = tex2D(_MainTex, i.uv + d * _CA).r;
        c.g = tex2D(_MainTex, i.uv).g;
        c.b = tex2D(_MainTex, i.uv - d * _CA).b;
        c += tex2D(_BloomTex, i.uv).rgb * _BloomIntensity;
        // Anamorphic streaks: the bloom smeared sideways off bright lights.
        half3 st = 0;
        [unroll] for (int s = 1; s <= 8; s++)
        {
            float w = exp(-s * 0.32);
            st += (tex2D(_BloomTex, i.uv + float2(s * 0.022, 0)).rgb + tex2D(_BloomTex, i.uv - float2(s * 0.022, 0)).rgb) * w;
        }
        half stl = max(st.r, max(st.g, st.b));
        c += _StreakTint.rgb * stl * _Streak * 0.25;
        // The project works in gamma space: tone map in (roughly) linear light, then back.
        c = pow(max(c, 0), 2.2) * _Exposure;
        c = saturate((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14)); // ACES (fitted)
        c = pow(c, 1 / 2.2);
        half l = dot(c, half3(0.2126, 0.7152, 0.0722));
        c = lerp(c, c * _ShadowTint.rgb * 2, (1 - l) * (1 - l) * _ShadowTint.a);
        c = lerp(c, c * _HighlightTint.rgb * 2, l * l * _HighlightTint.a);
        c = saturate((c - 0.5) * _Contrast + 0.5);
        l = dot(c, half3(0.2126, 0.7152, 0.0722));
        c = lerp(l.xxx, c, _Saturation);
        float2 v = d * float2(1.25, 1);
        c *= saturate(1 - _Vignette * dot(v, v) * 2.2);
        float n = frac(sin(dot(i.uv * 1000 + _Seed * 7.13, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
        float n2 = frac(sin(dot(i.uv * 1731 + _Seed * 3.71, float2(39.346, 11.135))) * 24634.6345) - 0.5;
        c += (n + n2) * _Grain * (1 - l * 0.6);
        return half4(saturate(c), 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragPrefilter
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragDown
               ENDCG }
        Pass { Blend One One
               CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragUp
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragDof
               #pragma target 3.5
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragMotion
               #pragma target 3.5
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragUber
               #pragma target 3.5
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragAO
               #pragma target 3.5
               ENDCG }
    }
}
