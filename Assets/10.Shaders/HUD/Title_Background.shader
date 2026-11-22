// 타이틀 화면 배경(전체 화면 RawImage)용 UI 셰이더.
// 푸른 밤(_MainTex): 달 둘레가 천천히 밝아졌다 어두워지고, 안개 두 겹이 서로 다른 속도로 흐른다(달 가까운 안개가 더 밝다).
//   횃불(_Torch0~2 위치)은 불꽃이 일렁이며 깜빡이고, 둘레를 따뜻한 빛으로 비춘다.
// 붉은 밤(_FireTex): 아지랑이(아래로 갈수록 세게 일렁임), 붉은 연기, 아래에서 튀어 오르는 불똥.
// _Burn(0~1): 오른쪽 위부터 왼쪽 아래로 노이즈를 따라 불타며 푸른 밤 → 붉은 밤으로 바뀐다. UI_TitleBackground가 넣는다.
//   불길 앞은 그을리고, 불꽃 테두리가 빛나고, 그 뒤는 까맣게 탄 자리를 지나 붉은 밤이 드러난다.
// _Cool(0~1): 붉은 밤이 식어 다시 푸른 밤으로 돌아간다. 불똥이 사그라들고 하얀 재가 천천히 떨어지며,
//   아래부터 화면이 식어 어두워진 뒤 그 밑에서 푸른 밤이 스며 나온다. 끝나면 UI_TitleBackground가 _Burn·_Cool을 0으로 되돌린다.
// _Intro(1~0): 타이틀 씬이 열릴 때의 시작 연출. 1이면 까맣게 그을린 화면(아래쪽이 붉게 달아오르고 불똥이 떠오름)이고,
//   0으로 내려가며 아래부터 식어 재가 떨어지고 그 밑에서 푸른 밤이 스며 나온다. UI_TitleBackground가 넣는다.
// 오른쪽(제목·메뉴 자리)과 아래쪽을 어둡게 깔아 글자가 잘 읽히게 한다.
Shader "HUD/Title Background"
{
    Properties
    {
        [PerRendererData] _MainTex ("Night Texture", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _FireTex ("Fire Texture", 2D) = "black" {}

        [Header(Fog)]
        _FogTex ("Fog Noise (R, G)", 2D) = "gray" {}
        _FogScale ("Fog Scale (화면 높이당 반복)", Float) = 1.1
        _FogSpeed ("Fog Speed 1/2 (화면 높이/s)", Vector) = (0.012, -0.008, 0, 0)
        _FogBand ("Fog Band (중심 v, 폭, 윗띠 중심 v, 윗띠 세기)", Vector) = (0.35, 0.21, 0.56, 0.35)
        _FogNightColor ("Night Fog Color", Color) = (0.55, 0.62, 0.78, 1)
        _FogNightStrength ("Night Fog Strength", Float) = 0.1
        _FogFireColor ("Fire Smoke Color", Color) = (0.2, 0.06, 0.04, 1)
        _FogFireStrength ("Fire Smoke Strength", Float) = 0.22

        [Header(Moon)]
        _MoonPos ("Moon Center (uv)", Vector) = (0.3047, 0.7917, 0, 0)
        _MoonRadius ("Moon Radius (화면 높이 비율)", Float) = 0.044
        _MoonColor ("Moon Glow Color", Color) = (0.62, 0.7, 0.88, 1)
        _MoonGlow ("Moon Glow Strength", Float) = 0.09
        _MoonPulse ("Moon Pulse (주기 초, 세기)", Vector) = (6, 0.25, 0, 0)
        _MoonFogLight ("Moonlit Fog Boost", Float) = 0.6

        [Header(Torches)]
        _Torch0 ("Torch 1 (uv x, uv y, 크기, 세기)", Vector) = (0.3984, 0.5278, 0.013, 1)
        _Torch1 ("Torch 2 (uv x, uv y, 크기, 세기)", Vector) = (0.5109, 0.5241, 0.012, 1)
        _Torch2 ("Torch 3 (uv x, uv y, 크기, 세기)", Vector) = (0.6755, 0.5843, 0.008, 0.8)
        _TorchColor ("Torch Color", Color) = (1, 0.5, 0.15, 1)
        _TorchFlame ("Torch Flame Strength", Float) = 1.8
        _TorchGlow ("Torch Glow Strength", Float) = 0.22
        _TorchWobble ("Torch Wobble (크기 비율)", Float) = 0.35
        _TorchSpeed ("Torch Flicker Speed", Float) = 1.8

        [Header(Heat Haze)]
        _HazeTex ("Haze Noise (R, G)", 2D) = "gray" {}
        _HazeScale ("Haze Scale (화면 높이당 반복)", Float) = 2.5
        _HazeSpeed ("Haze Rise Speed (화면 높이/s)", Float) = 0.07
        _HazeAmp ("Haze Strength (위, 아래 · uv)", Vector) = (0.0012, 0.0055, 0, 0)

        [Header(Embers)]
        _EmberColor ("Ember Color", Color) = (1, 0.5, 0.15, 1)
        _EmberStrength ("Ember Strength", Float) = 2.4
        _EmberCells ("Ember Cells (화면 높이당 칸 수)", Float) = 13
        _EmberSpeed ("Ember Rise Speed (화면 높이/s)", Float) = 0.11
        _EmberDensity ("Ember Density (0~1, 맨 아래 기준)", Float) = 0.14
        _EmberSize ("Ember Size (칸 비율)", Float) = 0.055

        [Header(Burn)]
        _Burn ("Burn Progress", Range(0, 1)) = 0
        [NoScaleOffset] _BurnNoise ("Burn Noise", 2D) = "gray" {}
        _BurnNoiseScale ("Burn Noise Scale (화면 높이당 반복)", Float) = 2.2
        _BurnRagged ("Burn Edge Raggedness", Float) = 0.22
        _BurnEdgeColor ("Burn Edge Color", Color) = (1, 0.45, 0.12, 1)
        _BurnEdgeWidth ("Burn Edge Width", Float) = 0.012
        _BurnCharWidth ("Burn Char Width", Float) = 0.05

        [Header(Cool Down)]
        _Cool ("Cool Progress", Range(0, 1)) = 0
        _CoolSoftness ("Cool Edge Softness", Float) = 0.4
        _CoolDarken ("Cool Darken", Float) = 0.65
        _AshColor ("Ash Color", Color) = (0.8, 0.78, 0.74, 1)
        _AshStrength ("Ash Strength", Float) = 0.9
        _AshCells ("Ash Cells (화면 높이당 칸 수)", Float) = 9
        _AshSpeed ("Ash Fall Speed (화면 높이/s)", Float) = 0.05
        _AshDensity ("Ash Density (0~1)", Float) = 0.3
        _AshSize ("Ash Size (칸 비율)", Float) = 0.07

        [Header(Intro)]
        _Intro ("Intro (1 = 그을린 화면, 0 = 푸른 밤)", Range(0, 1)) = 0
        _IntroCharColor ("Intro Char Color", Color) = (0.025, 0.012, 0.01, 1)
        _IntroGlowColor ("Intro Glow Color", Color) = (0.38, 0.07, 0.02, 1)
        _IntroGlow ("Intro Glow (높이, 세기)", Vector) = (0.55, 0.6, 0, 0)

        [Header(Overlay)]
        _OverlayNight ("Overlay Night Color", Color) = (0.02, 0.031, 0.059, 1)
        _OverlayFire ("Overlay Fire Color", Color) = (0.063, 0.016, 0.016, 1)
        _OverlayRight ("Right Overlay (오른쪽 끝, 26%, 46%, 60% 지점 진하기)", Vector) = (0.94, 0.82, 0.35, 0)
        _OverlayBottom ("Bottom Overlay (시작 v, 세기)", Vector) = (0.4, 0.6, 0, 0)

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _FireTex;
            sampler2D _FogTex;
            sampler2D _HazeTex;
            sampler2D _BurnNoise;
            fixed4 _Color;
            float4 _MainTex_ST;

            float _FogScale;
            float4 _FogSpeed;
            float4 _FogBand;
            fixed4 _FogNightColor;
            float _FogNightStrength;
            fixed4 _FogFireColor;
            float _FogFireStrength;

            float4 _MoonPos;
            float _MoonRadius;
            fixed4 _MoonColor;
            float _MoonGlow;
            float4 _MoonPulse;
            float _MoonFogLight;

            float4 _Torch0;
            float4 _Torch1;
            float4 _Torch2;
            fixed4 _TorchColor;
            float _TorchFlame;
            float _TorchGlow;
            float _TorchWobble;
            float _TorchSpeed;

            float _HazeScale;
            float _HazeSpeed;
            float4 _HazeAmp;

            fixed4 _EmberColor;
            float _EmberStrength;
            float _EmberCells;
            float _EmberSpeed;
            float _EmberDensity;
            float _EmberSize;

            float _Burn;
            float _BurnNoiseScale;
            float _BurnRagged;
            fixed4 _BurnEdgeColor;
            float _BurnEdgeWidth;
            float _BurnCharWidth;

            float _Cool;
            float _CoolSoftness;
            float _CoolDarken;
            fixed4 _AshColor;
            float _AshStrength;
            float _AshCells;
            float _AshSpeed;
            float _AshDensity;
            float _AshSize;

            float _Intro;
            fixed4 _IntroCharColor;
            fixed4 _IntroGlowColor;
            float4 _IntroGlow;

            fixed4 _OverlayNight;
            fixed4 _OverlayFire;
            float4 _OverlayRight;
            float4 _OverlayBottom;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            // 화면 비율(가로/세로)
            float Aspect()
            {
                return _ScreenParams.x / max(_ScreenParams.y, 1.0);
            }

            // 안개 띠: 아래쪽 넓은 띠 + 그보다 위의 옅은 띠
            float FogBand(float v)
            {
                float lower = exp(-pow((v - _FogBand.x) / _FogBand.y, 2.0));
                float upper = exp(-pow((v - _FogBand.z) / (_FogBand.y * 0.55), 2.0)) * _FogBand.w;
                return lower + upper;
            }

            // 두 겹 안개의 짙기(0~1)
            float FogAmount(float2 uv, float speedScale)
            {
                float2 p = float2(uv.x * Aspect(), uv.y) * _FogScale;
                float a = tex2D(_FogTex, p * float2(0.5, 1.0) + float2(_Time.y * _FogSpeed.x * speedScale, 0)).r;
                float b = tex2D(_FogTex, p * float2(0.5, 1.0) * 1.3 + float2(_Time.y * _FogSpeed.y * speedScale + 0.37, 0.21)).g;
                float n = a * 0.6 + b * 0.4;
                return saturate((n - 0.3) * 1.25) * FogBand(uv.y);
            }

            // 달 중심까지 거리(화면 높이 단위)
            float MoonDistance(float2 uv)
            {
                float2 d = (uv - _MoonPos.xy) * float2(Aspect(), 1.0);
                return length(d);
            }

            // 횃불 기준 좌표(횃불 크기 단위, 위가 +)
            float2 TorchLocal(float2 uv, float4 torch)
            {
                return (uv - torch.xy) * float2(Aspect(), 1.0) / max(torch.z, 1e-4);
            }

            // 불꽃 쪽으로 위로 흐르는 일렁임 값(-1~1)
            float2 TorchNoise(float2 local, float seed)
            {
                float2 p = local * 0.35 + float2(seed, -_Time.y * _TorchSpeed);
                return tex2D(_HazeTex, p).rg * 2.0 - 1.0;
            }

            // 깜빡임: 느린 출렁임 + 빠른 떨림
            float TorchFlicker(float seed)
            {
                float slow = tex2D(_BurnNoise, float2(_Time.y * 0.45 + seed, seed * 0.37)).r;
                float fast = sin(_Time.y * 13.0 + seed * 7.0) * sin(_Time.y * 7.3 + seed * 3.0);
                return 0.6 + 0.5 * slow + 0.12 * fast;
            }

            // 횃불 둘레의 그림을 위로 일렁이게 밀어 불꽃이 흔들려 보이게 한다
            float2 TorchWarp(float2 uv, float4 torch, float seed)
            {
                float2 local = TorchLocal(uv, torch);
                float weight = exp(-dot(local, local) / 6.0) * step(0.0, torch.w);
                float2 n = TorchNoise(local, seed);
                return n * float2(1.0, 0.5) * weight * _TorchWobble * torch.z * float2(1.0 / Aspect(), 1.0);
            }

            // 불꽃 모양(아래가 둥글고 위가 뾰족) + 둘레 빛
            float3 TorchLight(float2 uv, float4 torch, float seed)
            {
                float2 local = TorchLocal(uv, torch);
                float2 n = TorchNoise(local, seed);
                float rise = saturate(local.y + 0.5);
                float2 flameUv = float2(local.x * 1.3 + n.x * 0.45 * rise, local.y - 0.45 + n.y * 0.15);
                float width = 0.6 * (1.0 - saturate(flameUv.y * 0.5));
                float flame = saturate(1.0 - abs(flameUv.x) / max(width, 0.05)) * saturate(1.0 - abs(flameUv.y) / 1.8);
                flame *= flame;
                float3 flameColor = lerp(float3(1.0, 0.85, 0.55), _TorchColor.rgb, saturate(flameUv.y * 0.8 + 0.3));

                float d2 = dot(local, local);
                float glow = exp(-d2 / 14.0) + exp(-d2 / 90.0) * 0.3;
                float flicker = TorchFlicker(seed);
                return (flameColor * flame * _TorchFlame + _TorchColor.rgb * glow * _TorchGlow) * flicker * torch.w;
            }

            float3 NightColor(float2 uv)
            {
                float2 warp = TorchWarp(uv, _Torch0, 0.13) + TorchWarp(uv, _Torch1, 0.57) + TorchWarp(uv, _Torch2, 0.91);
                float3 color = tex2D(_MainTex, uv + warp).rgb;
                float moonDist = MoonDistance(uv);
                float near = exp(-pow(moonDist / (_MoonRadius * 14.0), 2.0));

                float fog = FogAmount(uv, 1.0) * (1.0 + _MoonFogLight * near);
                float fogAlpha = saturate(fog * _FogNightStrength);
                color = lerp(color, _FogNightColor.rgb, fogAlpha);

                // 달 둘레의 부드러운 빛. 아주 천천히 밝아졌다 어두워진다
                float pulse = 1.0 - _MoonPulse.y * 0.5 + _MoonPulse.y * 0.5 * sin(_Time.y * 6.2831853 / max(_MoonPulse.x, 0.01));
                float halo = exp(-pow(moonDist / (_MoonRadius * 2.2), 2.0)) * 0.6 + exp(-pow(moonDist / (_MoonRadius * 7.0), 2.0)) * 0.4;
                color += _MoonColor.rgb * halo * _MoonGlow * pulse;
                color += TorchLight(uv, _Torch0, 0.13) + TorchLight(uv, _Torch1, 0.57) + TorchLight(uv, _Torch2, 0.91);
                return color;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // 아래에서 위로 떠오르며 좌우로 흔들리는 불똥. 칸마다 하나씩, 일부 칸만 켠다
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
                // 위로 올라갈수록 식어서 어두워진다
                float heightFade = lerp(1.0, 0.35, cellV);
                return (core * core + halo * halo * 0.1) * flicker * heightFade;
            }

            // 위에서 천천히 떨어지며 흔들리는 하얀 재. 칸마다 하나씩, 일부 칸만 켠다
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

            float3 FireColor(float2 uv)
            {
                float2 hazeUv = float2(uv.x * Aspect(), uv.y) * _HazeScale + float2(0, -_Time.y * _HazeSpeed * _HazeScale);
                float2 haze = tex2D(_HazeTex, hazeUv).rg * 2.0 - 1.0;
                float amp = lerp(_HazeAmp.y, _HazeAmp.x, saturate(uv.y));
                float3 color = tex2D(_FireTex, uv + haze * amp).rgb;

                float smoke = FogAmount(uv, 1.6);
                color = lerp(color, _FogFireColor.rgb, saturate(smoke * _FogFireStrength));
                return color;
            }

            // 오른쪽(글자 자리)과 아래쪽을 어둡게 깐다
            float3 ApplyOverlay(float3 color, float2 uv, float3 overlayColor)
            {
                float fromRight = 1.0 - uv.x;
                float right = fromRight < 0.26 ? lerp(_OverlayRight.x, _OverlayRight.y, fromRight / 0.26)
                    : fromRight < 0.46 ? lerp(_OverlayRight.y, _OverlayRight.z, (fromRight - 0.26) / 0.2)
                    : fromRight < 0.6 ? lerp(_OverlayRight.z, 0.0, (fromRight - 0.46) / 0.14)
                    : 0.0;
                color = lerp(color, overlayColor, right);
                float bottom = saturate((_OverlayBottom.x - uv.y) / max(_OverlayBottom.x, 0.01)) * _OverlayBottom.y;
                return color * (1.0 - bottom);
            }

            // 아래부터 위로 식는다: 붉은 밤이 어두워졌다가 푸른 밤으로 바뀌고, 그동안 재가 떨어진다
            float3 CoolDown(float3 fire, float3 night, float2 uv, float noise)
            {
                float field = uv.y + noise * 0.12;
                float front = lerp(-0.3, 1.0 + _CoolSoftness * 2.0, _Cool);
                float cooled = saturate((front - field) / _CoolSoftness);
                float3 dimmed = fire * (1.0 - _CoolDarken * saturate(cooled * 2.0));
                float3 color = lerp(dimmed, night, smoothstep(0.35, 1.0, cooled));

                // 재는 식기 시작하면 나타났다가 끝에 다다르면 사라진다
                float ashEnvelope = saturate(_Cool * 4.0) * (1.0 - smoothstep(0.7, 1.0, _Cool));
                float ash = Ash(uv, 0.0) + Ash(uv, 1.0) * 0.6;
                return color + _AshColor.rgb * ash * _AshStrength * ashEnvelope;
            }

            // 시작 연출: 그을린 화면이 아래부터 식으며 푸른 밤이 드러난다 (CoolDown과 같은 방식)
            float3 IntroColor(float3 night, float2 uv)
            {
                float progress = 1.0 - _Intro;
                float2 aspectUv = float2(uv.x * Aspect(), uv.y);

                // 그을린 화면: 아래가 붉게 달아올라 일렁이고 불똥이 떠오른다. 식을수록 빛과 불똥이 사그라든다
                float flicker = 0.65 + 0.35 * tex2D(_BurnNoise, aspectUv * 1.4 + float2(0.0, -_Time.y * 0.05)).r;
                float glow = pow(saturate(1.0 - uv.y / max(_IntroGlow.x, 0.01)), 2.0) * _IntroGlow.y * flicker;
                float embers = Embers(uv, 0.0) + Embers(uv, 1.0) * 0.7 + Embers(uv, 2.0) * 0.45;
                float emberFade = 1.0 - smoothstep(0.0, 0.7, progress);
                float3 charred = _IntroCharColor.rgb + _IntroGlowColor.rgb * glow * (1.0 - progress)
                    + _EmberColor.rgb * embers * _EmberStrength * emberFade;

                float noise = tex2D(_BurnNoise, aspectUv * _BurnNoiseScale).r - 0.5;
                float field = uv.y + noise * 0.12;
                float front = lerp(-0.3, 1.0 + _CoolSoftness * 2.0, progress);
                float cooled = saturate((front - field) / _CoolSoftness);
                float3 color = lerp(charred, night, smoothstep(0.35, 1.0, cooled));

                // 재는 식기 시작하면 나타났다가 끝에 다다르면 사라진다
                float ashEnvelope = saturate(progress * 4.0) * (1.0 - smoothstep(0.7, 1.0, progress));
                float ash = Ash(uv, 0.0) + Ash(uv, 1.0) * 0.6;
                return color + _AshColor.rgb * ash * _AshStrength * ashEnvelope;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                float3 night = ApplyOverlay(NightColor(uv), uv, _OverlayNight.rgb);
                if (_Intro > 0.0)
                    return fixed4(IntroColor(night, uv) * IN.color.rgb, IN.color.a);

                if (_Burn <= 0.0)
                    return fixed4(night * IN.color.rgb, IN.color.a);

                float3 fire = ApplyOverlay(FireColor(uv), uv, _OverlayFire.rgb);
                float embers = Embers(uv, 0.0) + Embers(uv, 1.0) * 0.7 + Embers(uv, 2.0) * 0.45;
                float emberFade = 1.0 - smoothstep(0.0, 0.6, _Cool);
                fire += _EmberColor.rgb * embers * _EmberStrength * emberFade;

                // 오른쪽 위(0)에서 왼쪽 아래(1)로 커지는 값에 노이즈를 더해 불길 경계를 들쭉날쭉하게 만든다
                float2 noiseUv = float2(uv.x * Aspect(), uv.y) * _BurnNoiseScale;
                float noise = tex2D(_BurnNoise, noiseUv).r - 0.5;
                float flicker = (tex2D(_BurnNoise, noiseUv * 3.1 + _Time.y * 0.35).r - 0.5) * 0.012;
                float field = (1.0 - uv.x) * 0.55 + (1.0 - uv.y) * 0.45 + noise * _BurnRagged + flicker;
                float front = lerp(-0.12, 1.35, _Burn);
                float e = front - field;

                float scorch = saturate((e + _BurnCharWidth) / _BurnCharWidth);
                float3 before = night * (1.0 - 0.45 * scorch) + float3(0.3, 0.12, 0.03) * 0.2 * scorch;

                float reveal = saturate((e - _BurnCharWidth * 0.8) / (_BurnCharWidth * 1.6));
                float charBand = saturate(1.0 - abs(e - _BurnCharWidth * 0.5) / (_BurnCharWidth * 0.5));
                float3 after = fire * reveal * (1.0 - charBand * 0.9);

                float3 color = e > 0.0 ? after : before;
                float edge = pow(saturate(1.0 - abs(e - _BurnEdgeWidth * 0.4) / _BurnEdgeWidth), 1.5);
                float hot = saturate(1.0 - abs(e - _BurnEdgeWidth * 0.1) / (_BurnEdgeWidth * 0.35));
                float glow = saturate(1.0 - abs(e) / (_BurnEdgeWidth * 5.0));
                color += _BurnEdgeColor.rgb * (edge * 1.4 + glow * glow * 0.18) + float3(1.0, 0.85, 0.6) * hot * 0.9;

                if (_Cool > 0.0)
                    color = CoolDown(color, night, uv, noise);

                return fixed4(color * IN.color.rgb, IN.color.a);
            }
            ENDCG
        }
    }
}
