using System;

// 연출 하나
public interface ICinematic
{
    // 로그 · 디버그용 이름
    string Name { get; }

    // 연출 동안 플레이어 조작(Input System의 Player 액션 맵)을 막을지
    bool LocksPlayerInput { get; }

    // 연출 동안 화면 위에 그리는 HUD 캔버스를 숨길지
    bool HidesHud { get; }

    // 재생을 시작한다
    void Play(Action onFinished);

    // 지금 플레이어가 건너뛸 수 있는지 (ESC 두 번)
    bool CanSkip { get; }

    // 건너뛴다
    void Skip();
}
