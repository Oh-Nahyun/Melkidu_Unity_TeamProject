// 사망 화면용 UI 셰이더. 배경(전체 화면 RawImage)과 글자·선·마름모가 함께 쓴다.
// 배경(_IsOverlay = 1): 죽은 장면이 비쳐 보이도록 반투명하게 덮는다. 가운데는 옅고 가장자리로 갈수록 짙어지며,
//   가장자리에 붉은 기운이 돌고, 글자 뒤에 옅은 어두운 띠를 깔고, 불똥이 천천히 떠오른다.
// 글자 등(_IsOverlay = 0): 보통 UI처럼 그린다.
// _Burn(0~1): 타이틀 화면과 같은 모양으로 오른쪽 위부터 왼쪽 아래로 노이즈를 따라 불탄다. UI_DeathScreen이 넣는다.
//   불길 앞은 그을리고 불꽃 테두리가 빛난다. 지나간 자리의 배경은 까맣게 탄 불투명한 화면(아래쪽이 붉게 달아오르고 불똥이 튐)이 되고,
//   글자는 사라진다. 화면 좌표로 계산하므로 배경과 글자가 같은 경계를 따라 탄다.
Shader "HUD/Death Screen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [Toggle] _IsOverlay ("Is Overlay (전체 화면 배경)", Float) = 0

        [Header(Overlay)]
        _DimColor ("Dim Color", Color) = (0.16, 0.012, 0.01, 1)
        _DimAlpha ("Dim Alpha (가운데, 가장자리)", Vector) = (0.72, 0.96, 0, 0)
        _RimColor ("Rim Glow Color", Color) = (0.47, 0.1, 0.04, 1)
        _RimStrength ("Rim Glow Strength", Float) = 0.35
        _Band ("Text Band (중심 v, 반높이, 진하기, 가로로 진한 폭)", Vector) = (0.5, 0.12, 0.55, 0.25)

        [Header(Embers)]
        _EmberColor ("Ember Color", Color) = (1, 0.5, 0.15, 1)
        _EmberStrength ("Ember Strength (덮기 전, 탄 뒤)", Vector) = (0.8, 2.2, 0, 0)
        _EmberCells ("Ember Cells (화면 높이당 칸 수)", Float) = 13
        _EmberSpeed ("Ember Rise Speed (화면 높이/s)", Float) = 0.08
        _EmberDensity ("Ember Density (0~1, 맨 아래 기준)", Float) = 0.12
        _EmberSize ("Ember Size (칸 비율)", Float) = 0.055

        [Header(Char)]
        _CharColor ("Char Color", Color) = (0.025, 0.012, 0.01, 1)
        _CharGlowColor ("Char Glow Color", Color) = (0.38, 0.07, 0.02, 1)
        _CharGlow ("Char Glow (높이, 세기)", Vector) = (0.55, 0.6, 0, 0)

        [Header(Burn)]
        _Burn ("Burn Progress", Range(0, 1)) = 0
        [NoScaleOffset] _BurnNoise ("Burn Noise", 2D) = "gray" {}
        _BurnNoiseScale ("Burn Noise Scale (화면 높이당 반복)", Float) = 2.2
        _BurnRagged ("Burn Edge Raggedness", Float) = 0.22
        _BurnEdgeColor ("Burn Edge Color", Color) = (1, 0.45, 0.12, 1)
        _BurnEdgeWidth ("Burn Edge Width", Float) = 0.012
        _BurnCharWidth ("Burn Char Width", Float) = 0.05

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
            float _IsOverlay;

            fixed4 _DimColor;
            float4 _DimAlpha;
            fixed4 _RimColor;
            float _RimStrength;
            float4 _Band;

            fixed4 _EmberColor;
            float4 _EmberStrength;
            float _EmberCells;
            float _EmberSpeed;
            float _EmberDensity;
            float _EmberSize;

            fixed4 _CharColor;
            fixed4 _CharGlowColor;
            float4 _CharGlow;

            float _Burn;
            float _BurnNoiseScale;
            float _BurnRagged;
            fixed4 _BurnEdgeColor;
            float _BurnEdgeWidth;
            float _BurnCharWidth;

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

            // 화면 비율(가로/세로)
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

            // 아래에서 위로 떠오르며 좌우로 흔들리는 불똥. 칸마다 하나씩, 일부 칸만 켠다 (타이틀 배경과 같은 방식)
            float Embers(float2 uv, float layer)
            {
                float cells = _EmberCells * (1.0 + layer * 0.6);
                float speed = _EmberSpeed * (1.0 + layer * 0.35);
                float2 p = float2(uv.x * Aspect(), uv.y) * cells;
                p.y -= _Time.y * speed * cells;
                float2 cell = floor(p);
                float2 local = frac(p);
                float seed = Hash21(cell + layer * 17.0);
                // 칸 가운데 높이로 개수를 정한다. 위로 갈수록 적다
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
                float heightFade = lerp(1.0, 0.35, cellV);
                return (core * core + halo * halo * 0.1) * flicker * heightFade;
            }

            float EmberField(float2 uv)
            {
                return Embers(uv, 0.0) + Embers(uv, 1.0) * 0.7 + Embers(uv, 2.0) * 0.45;
            }

            // 불타기 전 배경: 반투명한 붉고 어두운 덮개 (rgb, 알파)
            float4 DimOverlay(float2 uv)
            {
                float2 q = (uv - 0.5) * 2.0;
                float r = length(q * float2(0.85, 1.0));
                float vignette = smoothstep(0.35, 1.35, r);
                float alpha = lerp(_DimAlpha.x, _DimAlpha.y, vignette);
                float3 color = _DimColor.rgb * (1.0 - vignette * 0.6);

                // 가장자리 안쪽에 도는 붉은 기운
                float rim = smoothstep(0.85, 1.3, r) * (1.0 - smoothstep(1.3, 1.6, r));
                color += _RimColor.rgb * rim * _RimStrength;

                // 글자 뒤의 옅은 어두운 띠: 세로로는 가운데가 짙고, 가로로는 양 끝에서 사라진다
                float bandY = exp(-pow((uv.y - _Band.x) / max(_Band.y, 0.001), 2.0));
                float bandX = 1.0 - smoothstep(_Band.w, 0.5, abs(uv.x - 0.5));
                float band = bandY * bandX * _Band.z;
                alpha = 1.0 - (1.0 - alpha) * (1.0 - band);
                color *= 1.0 - band;

                float embers = EmberField(uv) * _EmberStrength.x;
                color += _EmberColor.rgb * embers;
                alpha = max(alpha, saturate(embers));
                return float4(color, alpha);
            }

            // 다 탄 자리: 까맣게 탄 불투명한 화면. 아래쪽이 붉게 달아올라 일렁이고 불똥이 튄다
            float3 CharScreen(float2 uv)
            {
                float2 noiseUv = float2(uv.x * Aspect(), uv.y) * 1.4 + float2(0.0, -_Time.y * 0.05);
                float flicker = 0.65 + 0.35 * tex2D(_BurnNoise, noiseUv).r;
                float glow = pow(saturate(1.0 - uv.y / max(_CharGlow.x, 0.01)), 2.0) * _CharGlow.y * flicker;
                float3 color = _CharColor.rgb + _CharGlowColor.rgb * glow;
                return color + _EmberColor.rgb * EmberField(uv) * _EmberStrength.y;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                bool isOverlay = _IsOverlay > 0.5;

                float4 color;
                if (isOverlay)
                    color = DimOverlay(uv);
                else
                    color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                if (_Burn > 0.0)
                {
                    // 오른쪽 위(0)에서 왼쪽 아래(1)로 커지는 값에 노이즈를 더해 불길 경계를 들쭉날쭉하게 만든다 (타이틀 배경과 같은 모양)
                    float2 noiseUv = float2(uv.x * Aspect(), uv.y) * _BurnNoiseScale;
                    float noise = tex2D(_BurnNoise, noiseUv).r - 0.5;
                    float flicker = (tex2D(_BurnNoise, noiseUv * 3.1 + _Time.y * 0.35).r - 0.5) * 0.012;
                    float field = (1.0 - uv.x) * 0.55 + (1.0 - uv.y) * 0.45 + noise * _BurnRagged + flicker;
                    float front = lerp(-0.12, 1.35, _Burn);
                    float e = front - field;

                    // 불길 앞은 그을린다
                    float scorch = saturate((e + _BurnCharWidth) / _BurnCharWidth);
                    float edge = pow(saturate(1.0 - abs(e - _BurnEdgeWidth * 0.4) / _BurnEdgeWidth), 1.5);
                    float hot = saturate(1.0 - abs(e - _BurnEdgeWidth * 0.1) / (_BurnEdgeWidth * 0.35));
                    float glow = saturate(1.0 - abs(e) / (_BurnEdgeWidth * 5.0));
                    float3 fire = _BurnEdgeColor.rgb * (edge * 1.4 + glow * glow * 0.18) + float3(1.0, 0.85, 0.6) * hot * 0.9;

                    if (isOverlay)
                    {
                        float3 before = color.rgb * (1.0 - 0.45 * scorch) + float3(0.3, 0.12, 0.03) * 0.2 * scorch;
                        float beforeAlpha = lerp(color.a, 1.0, scorch * 0.5);
                        float charBand = saturate(1.0 - abs(e - _BurnCharWidth * 0.5) / (_BurnCharWidth * 0.5));
                        float3 after = CharScreen(uv) * (1.0 - charBand * 0.7);
                        color.rgb = (e > 0.0 ? after : before) + fire;
                        color.a = e > 0.0 ? 1.0 : max(beforeAlpha, saturate(edge + glow * 0.5));
                    }
                    else
                    {
                        // 글자는 그을리다가 불꽃 테두리에서 빛난 뒤 사라진다
                        float gone = saturate((e - _BurnEdgeWidth * 0.5) / (_BurnEdgeWidth * 0.5));
                        color.rgb = color.rgb * (1.0 - 0.5 * scorch) + fire;
                        color.a *= 1.0 - gone;
                    }
                }

                if (isOverlay)
                    color.a *= IN.color.a;

                return color;
            }
            ENDCG
        }
    }
}
