// 엔딩 화면 글자·그을린 띠용 UI 셰이더.
// _Reveal(0~1): 화면 가운데부터 양옆으로 노이즈를 따라 불길이 번지며 그림이 드러난다. UI_EndingScreen이 묶음마다 넣는다.
//   막 드러난 자리는 불꽃 테두리가 빛나고, 그 뒤는 주황빛으로 달아올랐다가 원래 색으로 식는다.
//   화면 좌표로 계산하므로 같은 묶음의 글자·선·띠가 같은 경계를 따라 드러난다.
// _EmberFlicker(0 또는 1): 그림 안의 주황색 불씨(빨강이 파랑보다 훨씬 강한 점)만 골라 제각각 밝아졌다 어두워지게 한다. 그을린 띠에만 켠다.
Shader "HUD/Ending Reveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Reveal)]
        _Reveal ("Reveal Progress", Range(0, 1)) = 1
        [NoScaleOffset] _BurnNoise ("Burn Noise", 2D) = "gray" {}
        _BurnNoiseScale ("Burn Noise Scale (화면 높이당 반복)", Float) = 2.2
        _BurnRagged ("Burn Edge Raggedness", Float) = 0.25
        _BurnEdgeColor ("Burn Edge Color", Color) = (1, 0.45, 0.12, 1)
        _BurnEdgeWidth ("Burn Edge Width", Float) = 0.03
        _HotColor ("Hot Color (막 드러난 색)", Color) = (1, 0.55, 0.2, 1)
        _CoolWidth ("Cool Width (식는 데 걸리는 폭)", Float) = 0.35
        _HotStrength ("Hot Strength (달아오르는 세기)", Range(0, 1)) = 0.85

        [Header(Ember Flicker)]
        [Toggle] _EmberFlicker ("Ember Flicker", Float) = 0
        _EmberThreshold ("Ember Threshold (빨강 - 파랑)", Float) = 0.3
        _FlickerRange ("Flicker Brightness (어두울 때, 밝을 때)", Vector) = (0.25, 1.35, 0, 0)
        _FlickerScale ("Flicker Noise Scale (화면 높이당 반복)", Float) = 9
        _FlickerSpeed ("Flicker Speed", Float) = 0.35

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _BurnNoise;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _MainTex_ST;

            float _Reveal;
            float _BurnNoiseScale;
            float _BurnRagged;
            fixed4 _BurnEdgeColor;
            float _BurnEdgeWidth;
            fixed4 _HotColor;
            float _CoolWidth;
            float _HotStrength;

            float _EmberFlicker;
            float _EmberThreshold;
            float4 _FlickerRange;
            float _FlickerScale;
            float _FlickerSpeed;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.screenPos = ComputeScreenPos(OUT.vertex);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;
                float2 uv = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float2 noiseUv = float2(uv.x * aspect, uv.y);

                // 불씨: 주황색 점만 골라 화면 위치마다 다른 박자로 밝아졌다 어두워진다
                if (_EmberFlicker > 0.5)
                {
                    float ember = saturate((color.r - color.b - _EmberThreshold) * 4.0);
                    float2 p = noiseUv * _FlickerScale;
                    float t = _Time.y * _FlickerSpeed;
                    float a = tex2D(_BurnNoise, p + float2(t, t * 0.6)).r;
                    float b = tex2D(_BurnNoise, p * 1.7 - float2(t * 0.8, t * 1.3)).r;
                    float pulse = saturate((a * b) * 2.6);
                    float brightness = lerp(_FlickerRange.x, _FlickerRange.y, pulse);
                    color.rgb *= lerp(1.0, brightness, ember);
                    color.a *= lerp(1.0, saturate(0.4 + brightness * 0.6), ember);
                }

                // 가운데(0)에서 양옆(1)으로 커지는 값에 노이즈를 더해 불길 경계를 들쭉날쭉하게 만든다
                float noise = tex2D(_BurnNoise, noiseUv * _BurnNoiseScale).r - 0.5;
                float flicker = (tex2D(_BurnNoise, noiseUv * _BurnNoiseScale * 3.1 + _Time.y * 0.35).r - 0.5) * 0.015;
                float field = abs(uv.x - 0.5) * 2.0 * 0.85 + noise * _BurnRagged + flicker;
                float front = lerp(-0.3, 1.6, _Reveal);
                float e = front - field;

                // 아직 불길이 닿지 않은 곳은 보이지 않는다. 경계를 지나며 달아올랐다가 식는다
                float shown = saturate(e / (_BurnEdgeWidth * 0.5));
                float hot = 1.0 - saturate(e / max(_CoolWidth, 1e-4));
                float edge = saturate(1.0 - abs(e - _BurnEdgeWidth * 0.5) / _BurnEdgeWidth);
                color.rgb = lerp(color.rgb, _HotColor.rgb, hot * hot * _HotStrength) + _BurnEdgeColor.rgb * edge * edge * 1.2;
                color.a *= shown;
                return color;
            }
            ENDCG
        }
    }
}
