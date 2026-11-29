using System.Collections.Generic;
using UnityEngine;

// 빛무리가 안내하는 길 하나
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

    // 나타날 때 카메라가 빛무리를 잠깐 비출지
    [SerializeField] private bool _focusCamera = true;

    // 다음 구역
    [SerializeField] private StageZone _destination;

    // 경유점 (지면 위 월드 좌표)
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
