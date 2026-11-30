using UnityEngine;

// 구역 경계의 변 하나를 어떻게 막을지
public enum ZoneEdgeMode
{
    // 항상 막힌 투명 벽
    [InspectorName("벽")]
    Wall,

    // 코드로 닫고 여는 투명 벽 (결계)
    [InspectorName("출입구")]
    Gate,

    // 벽 없음
    [InspectorName("뚫림")]
    Open,

    // 다음 구역으로 나가는 곳. 구역을 정화하기 전까지 늘 막혀 있고, 정화한 뒤에는 출입구처럼 닫고 연다
    // (씬에 정수로 저장되므로 새 값은 맨 뒤에 추가한다)
    [InspectorName("출구")]
    Exit
}
