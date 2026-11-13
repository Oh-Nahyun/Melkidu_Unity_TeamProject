// HUD 바·칼날 채움용 UI 셰이더.
// 스프라이트 색(고정 그라데이션) 위에 끊김 없이 이어지는 결 텍스처 3장을 서로 다른 속도로 흘려 밝기를 바꾸고,
// 표면을 지나가는 반짝임을 더한다. RectMask2D·Mask를 지원한다.
// Linear 색 공간 보정: 반투명 가장자리가 시안(sRGB 합성)처럼 보이도록 알파를 다시 맞춘다(_AlphaGamma 1이면 끔).
// 전역값 _HudDesaturate(0~1): 스테이지 클리어 때 HUD가 잿빛으로 식는 연출. UI_HudCalm이 넣어 준다.
// _Burn*: UI_BurnAway가 이 HUD 묶음만 복제한 머티리얼에 넣는 타서 사라지는 연출 값(HUD_Burn.cginc). 기본값이면 아무 효과 없음.
Shader "HUD/UI Flow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _FlowTex1 ("Flow 1 (A)", 2D) = "gray" {}
        _FlowTex2 ("Flow 2 (A)", 2D) = "gray" {}
        _FlowTex3 ("Flow 3 (A)", 2D) = "gray" {}
        _FlowSpeed ("Flow Speed 1/2/3 (uv/s)", Vector) = (0.045, 0.085, -0.06, 0)
        _FlowAmp ("Flow Strength 1/2/3", Vector) = (0.22, 0.12, 0.16, 0)
        _FlowBase ("Flow Base Brightness", Float) = 0.92
        _FlowMin ("Flow Min", Float) = 0.55
        _FlowMax ("Flow Max", Float) = 1.45
        [Toggle] _FlowVertical ("Flow Along V (blade)", Float) = 0

        _GlintColor ("Glint Color", Color) = (1, 0.85, 0.7, 1)
        _GlintStrength ("Glint Strength", Float) = 0.4
        _GlintSpeed ("Glint Speed (uv/s)", Float) = 0.5
        _GlintPeriod ("Glint Period (uv)", Float) = 1.5
        _GlintWidth ("Glint Width (uv)", Float) = 0.04
        _AlphaGamma ("Alpha Gamma (Linear 보정, 1 = 끔)", Float) = 2.2

        [HideInInspector] [NoScaleOffset] _BurnNoise ("Burn Noise", 2D) = "gray" {}
        [HideInInspector] _BurnProgress ("Burn Progress", Float) = 0
        [HideInInspector] _BurnRect ("Burn Rect (screen px)", Vector) = (0, 0, 1, 1)
        [HideInInspector] _BurnNoiseScale ("Burn Noise Scale (px)", Float) = 90
        [HideInInspector] _BurnWidth ("Burn Edge Width", Float) = 0.07
        [HideInInspector] _BurnEdgeColor ("Burn Edge Color", Color) = (1, 0.5, 0.15, 1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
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
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "HUD_Burn.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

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
                float4 worldPosition : TEXCOORD1;
                half4 mask : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _FlowTex1;
            sampler2D _FlowTex2;
            sampler2D _FlowTex3;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;

            float4 _FlowSpeed;
            float4 _FlowAmp;
            float _FlowBase;
            float _FlowMin;
            float _FlowMax;
            float _FlowVertical;
            fixed4 _GlintColor;
            float _GlintStrength;
            float _GlintSpeed;
            float _GlintPeriod;
            float _GlintWidth;
            float _AlphaGamma;
            float _HudDesaturate;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float4 vPosition = UnityObjectToClipPos(v.vertex);
                OUT.worldPosition = v.vertex;
                OUT.vertex = vPosition;

                float2 pixelSize = vPosition.w;
                pixelSize /= float2(1, 1) * abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float4 clampedRect = clamp(_ClipRect, -2e10, 2e10);
                OUT.mask = half4(v.vertex.xy * 2 - clampedRect.xy - clampedRect.zw,
                    0.25 / (0.25 * half2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize.xy)));

                OUT.screenPos = ComputeScreenPos(vPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            // 흐름 방향 좌표(along)만 시간에 따라 밀고, 결 값은 알파에 저장되어 있다(0.5 = 0)
            float SampleFlow(sampler2D tex, float along, float across, float speed)
            {
                float a = frac(along - _Time.y * speed);
                float2 uv = _FlowVertical > 0.5 ? float2(across, a) : float2(a, across);
                return tex2D(tex, uv).a * 2 - 1;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                float along = _FlowVertical > 0.5 ? IN.texcoord.y : IN.texcoord.x;
                float across = _FlowVertical > 0.5 ? IN.texcoord.x : IN.texcoord.y;
                float f1 = SampleFlow(_FlowTex1, along, across, _FlowSpeed.x);
                float f2 = SampleFlow(_FlowTex2, along, across, _FlowSpeed.y);
                float f3 = SampleFlow(_FlowTex3, along, across, _FlowSpeed.z);
                float brightness = _FlowBase + _FlowAmp.x * f1 + _FlowAmp.y * f2 + _FlowAmp.z * f3;
                color.rgb *= clamp(brightness, _FlowMin, _FlowMax);

                float glintPos = fmod(_Time.y * _GlintSpeed, _GlintPeriod) - (_GlintPeriod - 1) * 0.5;
                float glintDist = (along - glintPos) / max(_GlintWidth, 1e-4);
                color.rgb += _GlintColor.rgb * (_GlintStrength * exp(-glintDist * glintDist));

                color.a = 1 - pow(1 - saturate(color.a), _AlphaGamma);

                float hudGray = dot(color.rgb, float3(0.299, 0.587, 0.114));
                color.rgb = lerp(color.rgb, hudGray * float3(0.95, 0.97, 1.02), _HudDesaturate);
                ApplyHudBurn(color, IN.screenPos, 1.0);

                #ifdef UNITY_UI_CLIP_RECT
                half2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(IN.mask.xy)) * IN.mask.zw);
                color.a *= m.x * m.y;
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
