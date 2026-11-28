using System.Collections;
using UnityEngine;

// 일시정지(GameTimeController.Pause: 일시정지 메뉴 · 계속하기 카운트다운 · 튜토리얼 팝업) 동안은 멈추는 실제 시간.
public static class UnpausedTime
{
    // 지금 일시정지 중인지
    public static bool IsPaused => GameTimeController.Instance != null && GameTimeController.Instance.IsPaused;

    // 이번 프레임의 실제 시간
    public static float DeltaTime => IsPaused ? 0f : Time.unscaledDeltaTime;

    // 일시정지한 시간을 빼고 seconds초(실제 시간)를 기다린다
    public static IEnumerator Wait(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += DeltaTime;
            yield return null;
        }
    }
}
