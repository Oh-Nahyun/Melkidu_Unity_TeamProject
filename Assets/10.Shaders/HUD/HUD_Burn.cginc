// HUD 묶음이 타서 사라지는 연출(UI_BurnAway가 값을 넣는다). _BurnProgress가 0이면 아무 것도 하지 않는다.
// 오른쪽 끝부터 노이즈를 따라 왼쪽으로 타 들어간다. 불꽃 테두리가 빛나고, 그 바로 앞은 검게 그을린다.
#ifndef HUD_BURN_INCLUDED
#define HUD_BURN_INCLUDED

sampler2D _BurnNoise;
float _BurnProgress;
float4 _BurnRect;       // 타는 영역(화면 픽셀): x, y, 너비, 높이
float _BurnNoiseScale;  // 노이즈 한 칸 크기(화면 픽셀)
float _BurnWidth;       // 불꽃 테두리 폭(타는 비율 단위)
fixed4 _BurnEdgeColor;

// x = 남은 정도(0이면 다 탐), y = 불꽃 테두리 세기, z = 그을림 세기
float3 HudBurn(float4 screenPos)
{
    float2 px = screenPos.xy / screenPos.w * _ScreenParams.xy;
    float u = saturate((px.x - _BurnRect.x) / max(_BurnRect.z, 1.0));
    float n = tex2D(_BurnNoise, px / max(_BurnNoiseScale, 1.0)).r;
    float field = (1.0 - u) * 0.8 + n * 0.35;
    float threshold = lerp(-0.2, 1.05, _BurnProgress);
    float d = field - threshold;
    float keep = saturate(d / 0.012);
    float edge = saturate(1.0 - d / _BurnWidth) * keep;
    float charred = saturate(1.0 - d / (_BurnWidth * 3.0));
    return float3(keep, edge * edge, charred);
}

// glow: 1 = 불꽃 테두리를 더함(일반 이미지·바), 0 = 잘라내기·그을림만(빛 효과)
void ApplyHudBurn(inout half4 color, float4 screenPos, float glow)
{
    if (_BurnProgress <= 0.0)
        return;

    float3 b = HudBurn(screenPos);
    color.rgb *= lerp(1.0, 0.18, b.z);
    color.rgb += _BurnEdgeColor.rgb * b.y * glow * 2.5;
    color.a *= b.x;
}

#endif
