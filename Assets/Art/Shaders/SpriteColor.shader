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
        _FutureSelect ("Future Select", Float) = 0
        _PastShinePhase ("Past Shine Phase", Float) = 0
        _EchoGate ("Echo Gate", Float) = 0
        _Offer ("Offer", Float) = 0
        _Life ("Life", Float) = 0
        _Mute ("Mute", Float) = 0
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
            float _FutureSelect;
            float _PastShinePhase;
            float _EchoGate;
            float _Offer;
            float _Life;
            float _Mute;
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
                // Always role-gated when the piece opts in via _UseCamFuture.
                float futureGate = _UseCamFuture > 0.5 ? saturate(_CarolCamFuture) : 1.0;
                float pastView = saturate(_CarolPastView) * (1.0 - saturate(_CarolCamFuture));
                float hiAmt = saturate(_Highlight) * futureGate;
                float life = saturate(_Life);
                float grayAmt = max(saturate(_Gray), saturate(_CarolCamGray));
                grayAmt *= 1.0 - saturate(max(hiAmt, _FutureOnly));
                grayAmt *= 1.0 - life;
                float g = dot(c.rgb, float3(0.299, 0.587, 0.114));
                // Light blue over the gray. Easy to miss if you are not looking for it.
                float3 eye = float3(0.78, 0.9, 0.98);
                float3 cold = g * eye;
                float futureWash = saturate(_CarolCamFuture);
                c.rgb = lerp(c.rgb, cold, grayAmt * lerp(0.15, 0.55, futureWash));

                // Future danger — soft red rim, not a filled square.
                float edge = max(abs(i.uv.x - 0.5), abs(i.uv.y - 0.5));
                float rim = smoothstep(0.22, 0.48, edge) * (1.0 - smoothstep(0.48, 0.55, edge));
                float breath = 0.72 + 0.28 * sin(_Time.y * 1.8 + _PastShinePhase * 6.283);
                float crackWave = sin((i.uv.x + i.uv.y) * 14.0 + _Time.y * 0.9);
                float crack = smoothstep(0.82, 0.98, crackWave) * (1.0 - edge * 1.4);
                c.rgb += float3(1.0, 0.32, 0.22) * hiAmt * rim * breath * 0.85;
                c.rgb += float3(1.0, 0.55, 0.3) * hiAmt * crack * 0.35;
                c.rgb = lerp(c.rgb, float3(1.0, 0.45, 0.35), hiAmt * 0.12 * breath);

                float pastGrade = pastView * (1.0 - life);
                if (pastGrade > 0.001)
                {
                    float paperLuma = dot(c.rgb, float3(0.299, 0.587, 0.114));
                    float3 paper = float3(paperLuma, paperLuma, paperLuma);
                    // Soft gray memory wash — volume does most of the grade.
                    c.rgb = lerp(c.rgb, paper, pastGrade * 0.12);
                }

                // Past aim — warm memory glow on the rim, no marching shine.
                float pastAmt = saturate(_PastSelect) * pastView;
                if (pastAmt > 0.001)
                {
                    float pastRim = smoothstep(0.18, 0.46, edge) * (1.0 - smoothstep(0.46, 0.54, edge));
                    float pastBreath = 0.7 + 0.3 * sin(_Time.y * 1.5 + _PastShinePhase * 4.0);
                    c.rgb += float3(1.0, 0.86, 0.55) * pastAmt * pastRim * pastBreath * 0.75;
                    c.rgb = lerp(c.rgb, float3(1.0, 0.92, 0.72), pastAmt * 0.14 * pastBreath);
                    c.a = saturate(c.a + pastAmt * pastRim * 0.08 * step(0.02, c.a));
                }

                // Future can right-click — soft light-blue rim (not the red danger highlight).
                float futureAmt = saturate(_FutureSelect) * futureGate;
                if (futureAmt > 0.001)
                {
                    float futRim = smoothstep(0.16, 0.45, edge) * (1.0 - smoothstep(0.45, 0.54, edge));
                    float futBreath = 0.72 + 0.28 * sin(_Time.y * 2.1 + _PastShinePhase * 5.0);
                    c.rgb += float3(0.55, 0.82, 1.0) * futureAmt * futRim * futBreath * 0.9;
                    c.rgb = lerp(c.rgb, float3(0.78, 0.92, 1.0), futureAmt * 0.2 * futBreath);
                    c.a = saturate(c.a + futureAmt * futRim * 0.12 * step(0.02, c.a));
                }

                // Present interact pulse — Present pane only in solo (Past/Future cams set view globals).
                float offerAmt = saturate(_Offer);
                if (_UseCamFuture > 0.5)
                {
                    offerAmt *= (1.0 - saturate(_CarolPastView)) * (1.0 - saturate(_CarolCamFuture));
                }

                if (offerAmt > 0.001)
                {
                    float breath = 0.75 + 0.25 * sin(_Time.y * 2.2);
                    float offerRim = smoothstep(0.2, 0.46, edge) * (1.0 - smoothstep(0.46, 0.54, edge));
                    c.rgb += float3(1.0, 0.92, 0.55) * offerAmt * offerRim * breath * 0.7;
                    c.rgb = lerp(c.rgb, float3(1.0, 0.95, 0.7), offerAmt * 0.12 * breath);
                }

                // Future-only tiles: cam gate only — danger reads as the X mark, not a red wash.
                if (_FutureOnly > 0.5 && _UseCamFuture > 0.5)
                {
                    c.a *= saturate(_CarolCamFuture);
                }

                // Held hazard stays on screen: grey, and more see-through.
                float mute = saturate(_Mute);
                if (mute > 0.001)
                {
                    float luma = dot(c.rgb, float3(0.299, 0.587, 0.114));
                    c.rgb = lerp(c.rgb, float3(luma, luma, luma), mute);
                    c.a *= lerp(1.0, 0.58, mute);
                }

                // 1 = Past only. 2 = Past and Future. Solo cameras each set the view globals.
                if (_EchoGate > 0.5 && _UseCamFuture > 0.5)
                {
                    float see = saturate(_CarolPastView);
                    if (_EchoGate > 1.5)
                    {
                        see = max(see, saturate(_CarolCamFuture));
                    }

                    c.a *= see;
                }

                return c;
            }
            ENDCG
        }
    }
}
