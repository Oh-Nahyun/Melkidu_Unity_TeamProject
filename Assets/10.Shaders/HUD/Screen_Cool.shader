// 씬이 열릴 때 그을린 화면이 식으며 게임 화면이 드러나는 전체 화면 UI 셰이더.
// _Cool(0~1): 0이면 까맣게 그을린 불투명한 화면(아래쪽이 붉게 달아올라 일렁이고 불똥이 떠오름. 사망·엔딩의 다 탄 화면과 같은 모습)이고,
//   1로 올라가며 아래부터 노이즈를 따라 식어 투명해지고, 그동안 하얀 재가 천천히 떨어진다. UI_ScreenCoolIn이 넣는다.
Shader "HUD/Screen Cool"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Cool)]
        _Cool ("Cool Progress", Range(0, 1)) = 0
        [NoScaleOffset] _BurnNoise ("Noise", 2D) = "gray" {}
        _NoiseScale ("Noise Scale (화면 높이당 반복)", Float) = 2.2
        _CoolSoftness ("Cool Edge Softness", Float) = 0.4

        [Header(Char)]
        _CharColor ("Char Color", Color) = (0.025, 0.012, 0.01, 1)
        _CharGlowColor ("Char Glow Color", Color) = (0.38, 0.07, 0.02, 1)
        _CharGlow ("Char Glow (높이, 세기)", Vector) = (0.55, 0.6, 0, 0)

        [Header(Embers)]
        _EmberColor ("Ember Color", Color) = (1, 0.5, 0.15, 1)
        _EmberStrength ("Ember Strength", Float) = 2.2
        _EmberCells ("Ember Cells (화면 높이당 칸 수)", Float) = 13
        _EmberSpeed ("Ember Rise Speed (화면 높이/s)", Float) = 0.08
        _EmberDensity ("Ember Density (0~1, 맨 아래 기준)", Float) = 0.12
        _EmberSize ("Ember Size (칸 비율)", Float) = 0.055

        [Header(Ash)]
        _AshColor ("Ash Color", Color) = (0.8, 0.78, 0.74, 1)
        _AshStrength ("Ash Strength", Float) = 0.9
        _AshCells ("Ash Cells (화면 높이당 칸 수)", Float) = 9
        _AshSpeed ("Ash Fall Speed (화면 높이/s)", Float) = 0.05
        _AshDensity ("Ash Density (0~1)", Float) = 0.3
        _AshSize ("Ash Size (칸 비율)", Float) = 0.07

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
                float4 screenPos : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _BurnNoise;
            fixed4 _Color;

            float _Cool;
            float _NoiseScale;
            float _CoolSoftness;

            fixed4 _CharColor;
            fixed4 _CharGlowColor;
            float4 _CharGlow;

            fixed4 _EmberColor;
            float _EmberStrength;
            float _EmberCells;
            float _EmberSpeed;
            float _EmberDensity;
            float _EmberSize;

            fixed4 _AshColor;
            float _AshStrength;
            float _AshCells;
            float _AshSpeed;
            float _AshDensity;
            float _AshSize;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.screenPos = ComputeScreenPos(OUT.vertex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            float Aspect()
            {
                return _ScreenParams.x / max(_ScreenParams.y, 1.0);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // 아래에서 위로 떠오르며 좌우로 흔들리는 불똥 (사망 화면과 같은 방식)
            float Embers(float2 uv, float layer)
            {
                float cells = _EmberCells * (1.0 + layer * 0.6);
                float speed = _EmberSpeed * (1.0 + layer * 0.35);
                float2 p = float2(uv.x * Aspect(), uv.y) * cells;
                p.y -= _Time.y * speed * cells;
                float2 cell = floor(p);
                float2 local = frac(p);
                float seed = Hash21(cell + layer * 17.0);
                float cellV = saturate((cell.y + 0.5) / cells + _Time.y * speed);
                if (seed > _EmberDensity * lerp(1.0, 0.12, cellV))
                    return 0.0;

                float2 center = float2(0.2 + 0.6 * Hash21(cell + 3.1), 0.2 + 0.6 * Hash21(cell + 7.7));
                center.x += sin(_Time.y * (1.2 + seed * 2.0) + seed * 40.0) * 0.18;
                float size = _EmberSize * (0.6 + Hash21(cell + 11.3)) / (1.0 + layer * 0.4);
                float d = length(local - center);
                float core = saturate(1.0 - d / size);
                float halo = saturate(1.0 - d / (size * 3.5));
                float flicker = 0.6 + 0.4 * sin(_Time.y * (6.0 + seed * 9.0) + seed * 20.0);
                return (core * core + halo * halo * 0.1) * flicker * lerp(1.0, 0.35, cellV);
            }

            // 위에서 천천히 떨어지며 흔들리는 하얀 재 (타이틀 배경과 같은 방식)
            float Ash(float2 uv, float layer)
            {
                float cells = _AshCells * (1.0 + layer * 0.7);
                float speed = _AshSpeed * (1.0 + layer * 0.4);
                float2 p = float2(uv.x * Aspect(), uv.y) * cells;
                p.y += _Time.y * speed * cells;
                float2 cell = floor(p);
                float2 local = frac(p);
                float seed = Hash21(cell + 31.0 + layer * 13.0);
                if (seed > _AshDensity)
                    return 0.0;

                float2 center = float2(0.2 + 0.6 * Hash21(cell + 5.3), 0.2 + 0.6 * Hash21(cell + 9.1));
                center.x += sin(_Time.y * (0.6 + seed) + seed * 30.0) * 0.25;
                float size = _AshSize * (0.5 + Hash21(cell + 2.7)) / (1.0 + layer * 0.5);
                float d = length((local - center) * float2(1.0, 1.6));
                float soft = saturate(1.0 - d / size);
                return soft * soft * (0.6 + 0.4 * seed);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float2 aspectUv = float2(uv.x * Aspect(), uv.y);

                // 그을린 화면. 식을수록 붉은 빛과 불똥이 사그라든다
                float flicker = 0.65 + 0.35 * tex2D(_BurnNoise, aspectUv * 1.4 + float2(0.0, -_Time.y * 0.05)).r;
                float glow = pow(saturate(1.0 - uv.y / max(_CharGlow.x, 0.01)), 2.0) * _CharGlow.y * flicker * (1.0 - _Cool);
                float embers = Embers(uv, 0.0) + Embers(uv, 1.0) * 0.7 + Embers(uv, 2.0) * 0.45;
                float emberFade = 1.0 - smoothstep(0.0, 0.7, _Cool);
                float3 color = _CharColor.rgb + _CharGlowColor.rgb * glow + _EmberColor.rgb * embers * _EmberStrength * emberFade;

                // 아래부터 노이즈를 따라 식으며 투명해진다
                float noise = tex2D(_BurnNoise, aspectUv * _NoiseScale).r - 0.5;
                float field = uv.y + noise * 0.12;
                float front = lerp(-0.3, 1.0 + _CoolSoftness * 2.0, _Cool);
                float cooled = saturate((front - field) / _CoolSoftness);
                float alpha = 1.0 - smoothstep(0.35, 1.0, cooled);

                // 재는 식기 시작하면 나타났다가 끝에 다다르면 사라진다
                float ashEnvelope = saturate(_Cool * 4.0) * (1.0 - smoothstep(0.7, 1.0, _Cool));
                float ash = (Ash(uv, 0.0) + Ash(uv, 1.0) * 0.6) * _AshStrength * ashEnvelope;
                color += _AshColor.rgb * ash;
                alpha = max(alpha, saturate(ash));
                return fixed4(color * IN.color.rgb, alpha * IN.color.a);
            }
            ENDCG
        }
    }
}
