Shader "Melkidu/VFX/SlashArc"
{
    Properties
    {
        [Header(Color)]
        [HDR] _CenterColor ("Center Color", Color) = (0.55, 0.62, 0.72, 1)
        [HDR] _EdgeColor ("Edge Color (Blade Side)", Color) = (0.8, 0.92, 1.15, 1)
        [HDR] _InnerStrokeColor ("Inner Stroke Color", Color) = (0.82, 0.85, 0.9, 1)
        [HDR] _SmokeColor ("Smoke Color", Color) = (0.82, 0.86, 0.92, 1)
        _ColorBias ("Color Gradient Power (Center To Edge)", Range(0.3, 8)) = 1.3
        _SmokeTint ("Smoke Tint By Gradient", Range(0, 1)) = 0.5

        [Header(Tip Highlight)]
        [HDR] _TipColor ("Tip Highlight Color", Color) = (1.4, 1.45, 1.5, 1)
        _TipWidth ("Tip Highlight Width", Range(0.005, 0.2)) = 0.035
        _TipVariation ("Tip Highlight Variation", Range(0, 1)) = 0.6
        _TipVariationScale ("Tip Highlight Variation Scale", Float) = 3

        [Header(Edge Opacity)]
        _EdgeOpacity ("Blade Edge Opacity (Max)", Range(0, 1)) = 0.85
        _EdgeRampStart ("Edge Ramp Start", Range(0, 0.99)) = 0.8

        [Header(Band Shape)]
        _HeadTaper ("Head Taper Length", Range(0.001, 0.5)) = 0.12
        _BandWobble ("Band Thickness Wobble", Range(0, 1)) = 0.5
        _BandWobbleScale ("Band Wobble Scale", Float) = 2.5

        [Header(Brush Strokes)]
        _StrokeRegionStart ("Stroke Region Start", Range(0, 0.95)) = 0.55
        _StrokeLanes ("Stroke Lanes", Float) = 14
        _StrokeOuterChance ("Stroke Chance (Outer)", Range(0, 1)) = 0.9
        _StrokeInnerChance ("Stroke Chance (Inner)", Range(0, 1)) = 0.1
        _StrokeOuterBias ("Stroke Outer Bias", Range(0.2, 6)) = 1.5
        _StrokeMinLength ("Stroke Cell Min Length", Range(0.05, 1)) = 0.18
        _StrokeMaxLength ("Stroke Cell Max Length", Range(0.05, 1.5)) = 0.5
        _StrokeMinWidth ("Stroke Min Width (Lane Ratio)", Range(0, 1)) = 0.35
        _StrokeMaxWidth ("Stroke Max Width (Lane Ratio)", Range(0, 1)) = 0.95
        _StrokeTaper ("Stroke Taper (Thin Ends)", Range(0.3, 4)) = 1.6
        _StrokeEdgeThicken ("Stroke Edge Thicken", Range(1, 2)) = 1.3
        _StrokeWobble ("Stroke Wobble", Range(0, 2)) = 0.5
        _StrokeOpacity ("Stroke Opacity", Range(0, 2)) = 0.55

        [Header(Smoke)]
        _SmokeScale ("Smoke Scale (Across)", Float) = 3
        _SmokeStretch ("Smoke Stretch (Along)", Float) = 2.5
        _SmokeSpeed ("Smoke Speed", Float) = 0.9
        _SmokeThreshold ("Smoke Threshold", Range(0, 1)) = 0.42
        _SmokeSoftness ("Smoke Softness", Range(0.01, 1)) = 0.35
        _SmokeOpacity ("Smoke Opacity", Range(0, 1)) = 0.32
        _SmokeInner ("Smoke Inner Limit", Range(0, 1)) = 0.05
        _SmokeOuter ("Smoke Full At", Range(0, 1)) = 0.45
        _SmokeFadeOut ("Smoke Fade Out Start", Range(0, 1)) = 0.75
        _SmokeSwirl ("Smoke Swirl", Range(0, 1)) = 0.35

        [Header(Body And Rim)]
        _BodyOpacity ("Body Opacity", Range(0, 1)) = 0.04
        _BodyPower ("Body Power", Range(0.5, 8)) = 4
        _RimWidth ("Rim Width", Range(0.005, 0.3)) = 0.025
        _RimOpacity ("Rim Opacity", Range(0, 2)) = 0.25

        [Header(Fade And Glow)]
        _Glow ("Glow", Range(0, 2)) = 0.15
        _TailPower ("Tail Fade Power", Range(0.2, 6)) = 1.1
        _HeadSoftness ("Head Softness", Range(0.001, 0.3)) = 0.05
        _InnerFade ("Inner Fade", Range(0.01, 1)) = 0.15
        _Erosion ("Erosion", Range(0, 1)) = 0
        _ErosionSoftness ("Erosion Softness", Range(0.01, 1)) = 0.3
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SlashArc"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SlashNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CenterColor;
                half4 _EdgeColor;
                half4 _InnerStrokeColor;
                half4 _SmokeColor;
                half _ColorBias;
                half _SmokeTint;
                half4 _TipColor;
                half _TipWidth;
                half _TipVariation;
                float _TipVariationScale;
                half _EdgeOpacity;
                half _EdgeRampStart;
                half _HeadTaper;
                half _BandWobble;
                float _BandWobbleScale;
                half _StrokeRegionStart;
                float _StrokeLanes;
                half _StrokeOuterChance;
                half _StrokeInnerChance;
                half _StrokeOuterBias;
                half _StrokeMinLength;
                half _StrokeMaxLength;
                half _StrokeMinWidth;
                half _StrokeMaxWidth;
                half _StrokeTaper;
                half _StrokeEdgeThicken;
                half _StrokeWobble;
                half _StrokeOpacity;
                float _SmokeScale;
                float _SmokeStretch;
                float _SmokeSpeed;
                half _SmokeThreshold;
                half _SmokeSoftness;
                half _SmokeOpacity;
                half _SmokeInner;
                half _SmokeOuter;
                half _SmokeFadeOut;
                half _SmokeSwirl;
                half _BodyOpacity;
                half _BodyPower;
                half _RimWidth;
                half _RimOpacity;
                half _Glow;
                half _TailPower;
                half _HeadSoftness;
                half _InnerFade;
                half _Erosion;
                half _ErosionSoftness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float StrokeLayer(float u, float v, float lanes, float seed, float regionStart)
            {
                float region = (v - regionStart) / max(1.0 - regionStart, 0.001);
                if (region <= 0.0) return 0.0;

                float wobble = SlashGradientNoise(float2(u * 3.0 + seed, region * 2.0 + seed)) * _StrokeWobble / lanes;
                float position = (region + wobble) * lanes;
                float laneId = floor(position);
                float laneV = saturate((laneId + 0.5) / lanes);

                float cellLength = lerp(_StrokeMinLength, _StrokeMaxLength, SlashHash(float2(laneId, seed + 2.1)));
                float cellShift = SlashHash(float2(laneId, seed + 4.3)) * cellLength;
                float cellPosition = (u + cellShift) / cellLength;
                float cellId = floor(cellPosition);
                float cellFraction = frac(cellPosition);

                float chanceHash = SlashHash(float2(laneId * 13.1 + cellId, seed));
                float shapeHash = SlashHash(float2(laneId * 7.7 + cellId, seed + 9.2));
                float widthHash = SlashHash(float2(laneId * 3.3 + cellId, seed + 17.5));

                float chance = lerp(_StrokeInnerChance, _StrokeOuterChance, pow(laneV, _StrokeOuterBias));
                float presence = step(chanceHash, chance);

                float strokeLength = lerp(0.55, 1.0, shapeHash);
                float strokeStart = (1.0 - strokeLength) * widthHash;
                float along = (cellFraction - strokeStart) / strokeLength;
                float inside = step(0.0, along) * step(along, 1.0);
                float taperBase = inside * abs(sin(PI * saturate(along)));
                float taper = pow(taperBase, _StrokeTaper * 0.5);

                float center = laneId + 0.5 + (shapeHash - 0.5) * 0.3;
                float distanceFromCenter = abs(position - center);
                float halfWidth = lerp(_StrokeMinWidth, _StrokeMaxWidth, widthHash) * 0.5 * taper * lerp(1.0, _StrokeEdgeThicken, laneV);
                float core = 1.0 - smoothstep(0.0, halfWidth + 0.001, distanceFromCenter);

                float brightness = lerp(0.45, 1.0, chanceHash / max(chance, 0.001));
                return presence * core * brightness * taper;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = saturate(input.uv.x);
                float v = saturate(input.uv.y);
                float time = _Time.y;

                float headTaper = smoothstep(0.0, _HeadTaper, u);
                float bandNoise = saturate(SlashGradientNoise(float2(u * _BandWobbleScale, 3.7)) * 0.7 + 0.5);
                float bandScale = headTaper * lerp(1.0, 0.55 + 0.9 * bandNoise, _BandWobble);
                float regionStart = saturate(1.0 - (1.0 - _StrokeRegionStart) * bandScale);
                float rampStart = min(saturate(1.0 - (1.0 - _EdgeRampStart) * bandScale), 0.995);

                float strokes = saturate(
                    StrokeLayer(u, v, _StrokeLanes, 1.0, regionStart)
                    + StrokeLayer(u, v, _StrokeLanes * 1.7, 7.0, regionStart) * 0.75
                    + StrokeLayer(u, v, _StrokeLanes * 2.6, 13.0, regionStart) * 0.5
                );

                float2 smokeUV = float2(u * _SmokeStretch - time * _SmokeSpeed, v * _SmokeScale);
                smokeUV.y += sin(smokeUV.x * 1.7 + time * 1.5) * _SmokeSwirl;
                smokeUV.x += sin(v * 4.0 + time) * _SmokeSwirl * 0.5;
                float2 warp = float2(SlashFbm(smokeUV * 0.7 + 3.1), SlashFbm(smokeUV * 0.7 + 7.7));
                float smokeBase = SlashFbm(smokeUV + warp * 1.8) * 0.5 + 0.5;
                float wisps = SlashFbm(smokeUV * float2(1.0, 2.5) + warp * 2.5 + 5.0) * 0.5 + 0.5;
                float smoke = smoothstep(_SmokeThreshold, _SmokeThreshold + _SmokeSoftness, smokeBase) * (0.55 + 0.7 * wisps);
                smoke *= smoothstep(_SmokeInner, _SmokeOuter, v) * (1.0 - smoothstep(_SmokeFadeOut, 1.0, v) * 0.85);

                float body = pow(v, _BodyPower) * _BodyOpacity;
                float rim = exp(-(1.0 - v) / _RimWidth);

                float lengthFade = pow(saturate(1.0 - u), _TailPower) * smoothstep(0.0, _HeadSoftness, u);
                float innerFade = smoothstep(0.0, _InnerFade, v);
                float erosion = smoothstep(_Erosion, _Erosion + _ErosionSoftness, smokeBase * 0.8 + v * 0.2);
                float fade = lengthFade * innerFade * erosion * input.color.a;

                float outerMix = pow(v, _ColorBias);
                half3 gradientColor = lerp(_CenterColor.rgb, _EdgeColor.rgb, outerMix);
                half3 strokeColor = lerp(_InnerStrokeColor.rgb, _EdgeColor.rgb, outerMix);
                half3 smokeColor = lerp(_SmokeColor.rgb, gradientColor, _SmokeTint);

                float strokeAlpha = strokes * _StrokeOpacity;
                float smokeAlpha = smoke * _SmokeOpacity;
                float rimAlpha = rim * _RimOpacity;

                float coverage = strokeAlpha + smokeAlpha + body + rimAlpha;
                float edgeRamp = smoothstep(rampStart, 1.0, v);
                float shapedCoverage = lerp(min(coverage, _EdgeOpacity), _EdgeOpacity, edgeRamp);
                float dither = (SlashHash(input.positionCS.xy) - 0.5) / 255.0;
                float alpha = saturate(shapedCoverage * fade + dither);

                half3 layeredColor = (strokeColor * strokeAlpha + smokeColor * smokeAlpha + gradientColor * body + _EdgeColor.rgb * rimAlpha) / max(coverage, 0.0001);
                half3 mixedColor = lerp(gradientColor, layeredColor, saturate(coverage * 5.0));
                half3 premultiplied = mixedColor * alpha;
                half3 glow = (strokeColor * strokeAlpha * outerMix + _EdgeColor.rgb * rimAlpha) * fade * _Glow;

                float tip = exp(-(1.0 - v) / (_TipWidth * max(bandScale, 0.2)));
                float tipVariation = lerp(1.0, saturate(SlashFbm(float2(u * _TipVariationScale - time * 0.5, 1.3)) * 1.2 + 0.6), _TipVariation);
                half3 tipGlow = _TipColor.rgb * tip * tipVariation * headTaper * fade;

                return half4(premultiplied + glow + tipGlow, alpha);
            }
            ENDHLSL
        }
    }
}
