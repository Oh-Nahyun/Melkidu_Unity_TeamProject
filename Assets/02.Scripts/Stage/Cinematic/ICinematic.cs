using System;

// 연출 하나. CinematicManager가 한 번에 하나씩 차례로 재생한다.
// 연출 본체(Timeline · 카메라 등)는 각 담당자 코드에 두고, 이것을 구현한 연결 쪽에서 그 코드를 부른다.
public interface ICinematic
{
    // 로그 · 디버그용 이름
    string Name { get; }

    // 연출 동안 플레이어 조작(Input System의 Player 액션 맵)을 막을지
    bool LocksPlayerInput { get; }

    // 연출 동안 화면 위에 그리는 HUD 캔버스를 숨길지
    bool HidesHud { get; }

    // 재생을 시작한다. 끝나면(또는 재생하지 못했으면) onFinished를 꼭 한 번 부른다
    void Play(Action onFinished);

    // 지금 플레이어가 건너뛸 수 있는지 (ESC 두 번). 건너뛸 수 없는 연출은 늘 false
    bool CanSkip { get; }

    // 건너뛴다. 정리를 마치면 onFinished를 부른다 (바로 또는 몇 프레임 뒤)
    void Skip();
}
