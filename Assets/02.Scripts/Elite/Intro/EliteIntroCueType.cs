// 엘리트 등장 Timeline이 보내는 신호 종류. EliteIntroCue 마커에 담겨 EliteIntroRig가 처리한다.
public enum EliteIntroCueType
{
    // 남은 잡몹이 겁먹고 달리기 시작한다
    VictimFlee,

    // 땅이 울린다 (약한 흔들림 + 소리)
    Rumble,

    // 게임 속도를 잠깐 늦춘다 (마커의 속도·시간 값 사용)
    SlowMotion,

    // 엘리트가 잡몹을 밟고 착지한다 (히트 스톱 + 강한 흔들림 + 이펙트 + 잡몹 사망)
    Stomp,

    // 엘리트가 포효한다. 이 순간에 엘리트 HP바를 띄운다
    Roar,

    // 지형 풀(디테일)을 숨긴다. 바닥 가까운 샷에서 밟힌 잡몹이 풀에 가리지 않게 한다. 컷이 바뀌는 순간에 건다.
    HideGrass,

    // 숨긴 지형 풀을 되돌린다. 컷이 바뀌는 순간에 건다.
    ShowGrass,

    // 밟혀 쓰러진 잡몹을 발치 샷 구도에 맞는 자리(엘리트 오른발 아래, 화면 가로)로 옮긴다. 컷이 바뀌는 순간에 건다.
    PlaceCrushedVictims
}
