using UnityEngine;

// 크레딧 연출이 쓰는 시간. 게임 속도와 상관없는 실제 시간이되, 한 프레임에 흐르는 시간을 MaxFrameDelta로 자른다.
// 씬이 막 켜졌을 때(한글 글꼴 글자판 만들기 · 셰이더 준비 등) 한 프레임이 몇 초씩 걸리면
// 실제 시간을 그대로 쓰는 연출은 그 몇 초를 한 번에 건너뛰어, 점화 · 로고가 드러나는 모습이 통째로 사라진다.
public static class CreditsTime
{
    // 한 프레임에 흐르게 둘 가장 긴 시간 (초). 이보다 오래 걸린 프레임은 느려진 것처럼 이어서 보여 준다
    private const float MaxFrameDelta = 1f / 20f;

    public static float DeltaTime => Mathf.Min(Time.unscaledDeltaTime, MaxFrameDelta);
}
