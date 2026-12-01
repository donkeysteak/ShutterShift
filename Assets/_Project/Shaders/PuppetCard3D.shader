// Unlit, double-sided cutout for the 3D wraith's painted cards. Same _Flash as "Puppet Sprite" (freeze flash,
// photo recoil, appearance switch) plus _Alpha for the vanish fade. Writes depth so the layered cards sort themselves.
Shader "Shutter Shift/Puppet Card 3D"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.18
        _FlashColor ("Flash Color", Color) = (0.85, 0.93, 1, 1)
        [PerRendererData] _Flash ("Flash", Range(0, 1)) = 0
        [PerRendererData] _Alpha ("Alpha", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Cull Off
        ZWrite On
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Tint;
            fixed4 _FlashColor;
            float _Cutoff;
            float _Flash;
            float _Alpha;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Tint;
                clip(c.a - _Cutoff);
                c.rgb = lerp(c.rgb, _FlashColor.rgb, saturate(_Flash));
                c.a *= _Alpha;
                return c;
            }
            ENDCG
        }
    }
}
