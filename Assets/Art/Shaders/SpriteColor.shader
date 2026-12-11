Shader "Carol/SpriteColor"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Gray ("Gray", Float) = 0
        _Highlight ("Highlight", Float) = 0
        _FutureOnly ("Future Only", Float) = 0
        _UseCamFuture ("Use Cam Future", Float) = 0
        _PastSelect ("Past Select", Float) = 0
        _PastShinePhase ("Past Shine Phase", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Gray;
            float _Highlight;
            float _FutureOnly;
            float _UseCamFuture;
            float _PastSelect;
            float _PastShinePhase;
            float _CarolCamGray;
            float _CarolCamFuture;
            float _CarolPastView;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float grayAmt = max(saturate(_Gray), saturate(_CarolCamGray));
                float g = dot(c.rgb, float3(0.299, 0.587, 0.114));
                c.rgb = lerp(c.rgb, g.xxx, grayAmt);

                float futureGate = _UseCamFuture > 0.5 ? saturate(_CarolCamFuture) : 1.0;
                float hiAmt = saturate(_Highlight) * futureGate;
                float pulse = 0.55 + 0.45 * sin(_Time.y * 5.0);
                c.rgb = lerp(c.rgb, float3(1.0, 0.32, 0.18), hiAmt * pulse);

                float pastAmt = saturate(_PastSelect) * saturate(_CarolPastView);
                if (pastAmt > 0.001)
                {
                    float phase = _PastShinePhase;
                    float speed = 0.28 + frac(phase * 1.7) * 0.22;
                    float band = i.uv.x * 0.7 + i.uv.y * 0.3;
                    float sweep = frac(band * 0.55 - _Time.y * speed + phase);
                    float shine = smoothstep(0.42, 0.5, sweep) * smoothstep(0.62, 0.5, sweep);
                    float edge = saturate(1.0 - abs(i.uv.x - 0.5) * 1.6) * saturate(1.0 - abs(i.uv.y - 0.5) * 1.6);
                    float soft = (0.1 + shine * 0.95) * pastAmt * (0.5 + edge * 0.5);
                    c.rgb += float3(0.75, 0.9, 1.0) * soft;
                }

                if (_FutureOnly > 0.5 && _UseCamFuture > 0.5)
                {
                    c.a *= saturate(_CarolCamFuture);
                }

                return c;
            }
            ENDCG
        }
    }
}
