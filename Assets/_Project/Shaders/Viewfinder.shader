// The viewfinder LCD (UI RawImage showing the lens camera's RenderTexture).
// Left knob error → blur, right knob error → double image (D-005 / D-020).
// _GlitchRect: the ghost's box in viewfinder UV; while _Glitch > 0 it is covered in static (cooldown, D-015).
// Only the viewfinder uses this material, so the glitch never shows with the camera lowered.
Shader "Shutter Shift/Viewfinder"
{
    Properties
    {
        [PerRendererData] _MainTex ("Lens", 2D) = "black" {}
        _Blur ("Blur (UV)", Float) = 0
        _Double ("Double offset (UV)", Float) = 0
        _DupOpacity ("Double opacity", Range(0, 1)) = 0.4
        _GlitchRect ("Glitch rect (xMin, yMin, xMax, yMax)", Vector) = (0, 0, 0, 0)
        _Glitch ("Glitch", Range(0, 1)) = 0
        _Static ("Full static", Range(0, 1)) = 0
        _Bright ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Blur, _Double, _DupOpacity, _Glitch, _Static, _Bright;
            float4 _GlitchRect;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // 13-tap disc blur; radius in UV
            float3 blurred(float2 uv)
            {
                if (_Blur <= 0.0001) return tex2D(_MainTex, uv).rgb;
                const float2 k[12] = {
                    float2(1, 0), float2(0.5, 0.866), float2(-0.5, 0.866), float2(-1, 0), float2(-0.5, -0.866), float2(0.5, -0.866),
                    float2(0.5, 0), float2(0.25, 0.433), float2(-0.25, 0.433), float2(-0.5, 0), float2(-0.25, -0.433), float2(0.25, -0.433) };
                float2 r = float2(_Blur * 0.5625, _Blur); // 16:9-ish aspect correction
                float3 c = tex2D(_MainTex, uv).rgb;
                [unroll] for (int i = 0; i < 12; i++) c += tex2D(_MainTex, uv + k[i] * r).rgb;
                return c / 13.0;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 c = blurred(i.uv);
                if (_Double > 0.0005)
                {
                    c = lerp(c, blurred(i.uv + float2(_Double, 0)), _DupOpacity);
                    c = lerp(c, blurred(i.uv - float2(_Double, 0)), _DupOpacity);
                }
                c *= _Bright;

                // cooldown: static over the ghost only
                if (_Glitch > 0 && i.uv.x > _GlitchRect.x && i.uv.x < _GlitchRect.z && i.uv.y > _GlitchRect.y && i.uv.y < _GlitchRect.w)
                {
                    float2 cell = floor((i.uv - _GlitchRect.xy) / max(_GlitchRect.zw - _GlitchRect.xy, 0.0001) * float2(48, 96));
                    float t = floor(_Time.y * 30);
                    float v = step(0.5, hash(cell + t));
                    float a = step(hash(cell * 1.7 + t + 3.1), 0.8) * _Glitch;
                    c = lerp(c, v.xxx, a);
                }

                // full-screen static burst (after a warning)
                if (_Static > 0)
                {
                    float2 cell = floor(i.uv * float2(128, 72));
                    float n = hash(cell + floor(_Time.y * 40));
                    c = lerp(c, n.xxx, _Static * 0.85);
                }
                return fixed4(c, 1) * i.color;
            }
            ENDCG
        }
    }
}
