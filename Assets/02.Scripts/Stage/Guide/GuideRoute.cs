using System.Collections.Generic;
using UnityEngine;

// 빛무리가 안내하는 길 하나 (예: 스테이지 1 → 스테이지 2).
// 시작 조건(_startTrigger)
// - 구역 정화: _clearedArea(정화한 구역의 웨이브 시작 영역)의 웨이브가 모두 끝나면, 정화 보상 화면이 사라진 뒤 시작한다
// - 구역에서 나감: 플레이어가 _leftZone(예: 훈련장) 밖으로 나가면 바로 시작한다. 훈련장은 결계를 닫지 않아 정화 순간이 없기 때문이다
// 빛무리는 경로 끝까지 안내하고, 플레이어가 끝점에 다다르거나 전투가 시작되면 흩어진다 (다음 구역에 들어서도 꺼지지 않는다).
// 경유점은 지면 위 월드 좌표다. 씬 뷰에서 찍는다 (GuideRouteEditor, StageZone 꼭짓점 편집과 같은 방식).
// 첫 점은 정화한 구역의 출구 앞(빛무리가 피어오르는 곳), 마지막 점은 플레이어를 데려갈 곳(다음 구역의 우물, 보스가 나오는 곳 등)에 둔다.
// 구역 NavMesh는 출입구를 막고 구워서 구역과 구역을 잇지 못하므로 쓰지 않는다 (「길찾기 (빛무리 안내) 세부 기획서」 3장).
public class GuideRoute : MonoBehaviour
{
    public const int MinPointCount = 2;

    public enum StartTrigger
    {
        [InspectorName("구역 정화")]
        ZoneCleared,

        [InspectorName("구역에서 나감")]
        LeaveZone
    }

    [SerializeField] private StartTrigger _startTrigger = StartTrigger.ZoneCleared;

    // (구역 정화) 이 구역의 웨이브가 모두 끝나면 안내를 시작한다
    [SerializeField] private WaveStartArea _clearedArea;

    // (구역에서 나감) 플레이어가 이 구역 밖으로 나가면 안내를 시작한다
    [SerializeField] private StageZone _leftZone;

    // 나타날 때 카메라가 빛무리를 잠깐 비출지. 걸어 나가는 중에 시점을 빼앗지 않도록 "구역에서 나감"은 끄는 것을 권한다
    [SerializeField] private bool _focusCamera = true;

    // 다음 구역. "초안 만들기"에서 경로 끝을 이 구역 출입구로 잡는 데 쓴다 (빛무리를 끄는 데는 쓰지 않는다)
    [SerializeField] private StageZone _destination;

    // 경유점 (지면 위 월드 좌표). 순서대로 따라간다
    [SerializeField] private List<Vector3> _points = new List<Vector3>();

    public StartTrigger Trigger => _startTrigger;
    public WaveStartArea ClearedArea => _startTrigger == StartTrigger.ZoneCleared ? _clearedArea : null;
    public StageZone LeftZone => _startTrigger == StartTrigger.LeaveZone ? _leftZone : null;
    public bool FocusCamera => _focusCamera;

    // 길이 시작되는 구역 (초안 만들기에 쓴다)
    public StageZone SourceZone => _startTrigger == StartTrigger.LeaveZone ? _leftZone : _clearedArea != null ? _clearedArea.Zone : null;
    public StageZone Destination => _destination;
    public int PointCount => _points.Count;
    public bool IsValid => _points.Count >= MinPointCount;

    public Vector3 GetPoint(int index)
    {
        return _points[index];
    }

    // 실행 중에 만든 길(부활했을 때 웨이브 시작 공간까지 안내 등)의 경유점을 정한다
    public void SetPoints(IReadOnlyList<Vector3> points)
    {
        _points.Clear();
        foreach (Vector3 point in points)
            _points.Add(point);
    }
}
