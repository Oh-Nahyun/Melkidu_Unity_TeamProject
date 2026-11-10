using UnityEngine;

// 구역 경계의 변 하나를 어떻게 막을지
public enum ZoneEdgeMode
{
    // 항상 막힌 투명 벽
    [InspectorName("벽")]
    Wall,

    // 코드로 닫고 여는 투명 벽 (결계). 다음 구역으로 가는 길에 둔다
    [InspectorName("출입구")]
    Gate,

    // 벽 없음. 다른 구역과 바로 붙어 있는 변에 쓴다
    [InspectorName("뚫림")]
    Open
}
