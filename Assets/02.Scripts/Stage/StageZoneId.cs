using UnityEngine;

// 스테이지 구역 종류. 진행 순서대로 둔다 (씬에 정수로 저장되므로 새 값은 맨 뒤에 추가한다)
public enum StageZoneId
{
    // 연습장 (게임 시작 위치)
    [InspectorName("연습장")]
    Tutorial,

    [InspectorName("스테이지 1")]
    Stage1,

    [InspectorName("스테이지 2")]
    Stage2,

    [InspectorName("보스 스테이지")]
    Boss,

    // 구역과 구역 사이를 잇는 이동용 길. 전투가 없고, 들어와도 출입구를 닫지 않는다
    [InspectorName("이동 길")]
    Path
}
