// HUD 일반 이미지(그을음, 바 칸, 원판, 화면 테두리, 이름 등)용 UI 셰이더.
// 프로젝트가 Linear 색 공간이라 반투명 UI가 Gamma 공간에서 만든 시안보다 연하고 뿌옇게 합성된다.
// 어두운 반투명 이미지가 시안과 같은 진하기로 보이도록 알파를 1 - (1 - a)^_AlphaGamma 로 다시 맞춘다(1이면 보정 없음).
// RectMask2D·Mask를 지원한다.
// 전역값 _HudDesaturate(0~1): 스테이지 클리어 때 HUD가 잿빛으로 식는 연출. UI_HudCalm이 넣어 준다.
// _Burn*: UI_BurnAway가 이 HUD 묶음만 복제한 머티리얼에 넣는 타서 사라지는 연출 값(HUD_Burn.cginc). 기본값이면 아무 효과 없음.
Shader "HUD/UI Default"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 1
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
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;
            float _Intensity;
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

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;
                color.a = 1 - pow(1 - saturate(color.a * _Intensity), _AlphaGamma);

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
