using UnityEngine;

// 엘리트 효과에 넘기는 값. 시작 위치는 Transform을 주면 그 위치를 계속 따라간다(손·무기 끝 시전 효과).
public sealed class EliteVfxData
{
    private readonly Transform _sourceTransform;
    private readonly Vector3 _sourcePosition;

    // 효과 크기 배율이 이미 곱해진 반지름. 0이면 반지름으로 크기를 맞추지 않는다.
    public float Radius { get; }

    public Vector3 Source => _sourceTransform != null ? _sourceTransform.position : _sourcePosition;

    public EliteVfxData(Transform source, float radius)
    {
        _sourceTransform = source;
        _sourcePosition = source.position;
        Radius = radius;
    }

    public EliteVfxData(Vector3 source, float radius)
    {
        _sourcePosition = source;
        Radius = radius;
    }
}
