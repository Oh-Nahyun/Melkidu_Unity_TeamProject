using UnityEngine;

// 낫 궤적의 판정·외형이 함께 쓰는 띠. 몸 중심점에서 낫 머리 쪽으로 뻗은 선분 하나로,
// 낫 날 끝보다 조금 안쪽(InnerInset)에서 시작해 날 끝보다 Reach 만큼 바깥까지 이어진다.
// 낫을 휘두르면 이 선분이 쓸고 지나간 면이 공격 범위이자 궤적 효과가 된다.
public class EliteSlashBand
{
    private const float MinSizeScale = 0.01f;

    // 지면 아래로 파고든 띠를 자를 때 지면에서 띄우는 높이 (m). 궤적이 바닥과 겹쳐 깜빡이지 않게 한다.
    private const float GroundLift = 0.05f;

    private readonly Transform _owner;
    private readonly Transform[] _points;
    private readonly float _pivotHeight;
    private readonly float _innerInset;
    private float _reach;

    public bool IsUsable => _points.Length >= 2;

    // 엘리트 크기 1 기준 띠 길이 (m). 판정 표본 수를 정할 때 쓴다.
    public float BaseLength => _innerInset + _reach;

    // points: 손잡이 → 자루 끝 → 날 순서. 첫 점(손잡이)을 뺀 나머지를 낫 머리로 본다.
    public EliteSlashBand(Transform owner, Transform[] points, float pivotHeight, float innerInset, float reach)
    {
        _owner = owner;
        _points = points ?? new Transform[0];
        _pivotHeight = pivotHeight;
        _innerInset = Mathf.Max(0f, innerInset);
        _reach = Mathf.Max(0f, reach);
    }

    // 플레이 중 인스펙터에서 바꾼 뻗는 거리를 판정과 궤적 효과에 함께 반영한다.
    public void SetReach(float reach)
    {
        _reach = Mathf.Max(0f, reach);
    }

    public Vector3 GetPivot(float sizeScale)
    {
        return _owner.position + Vector3.up * (_pivotHeight * Mathf.Max(MinSizeScale, sizeScale));
    }

    // 애니메이터가 뼈대를 움직인 뒤(LateUpdate)에 불러야 이번 프레임의 낫 위치를 읽는다.
    public void Evaluate(float sizeScale, out Vector3 inner, out Vector3 outer)
    {
        sizeScale = Mathf.Max(MinSizeScale, sizeScale);
        Vector3 pivot = GetPivot(sizeScale);

        // 낫 머리(자루 끝·날) 가운데로 방향을 잡아, 가장 먼 점이 바뀌어도 방향이 튀지 않게 한다.
        Vector3 head = Vector3.zero;
        for (int i = 1; i < _points.Length; i++)
        {
            head += _points[i].position;
        }

        head /= _points.Length - 1;
        Vector3 toHead = head - pivot;
        Vector3 direction = toHead.sqrMagnitude > Mathf.Epsilon ? toHead.normalized : _owner.forward;

        float tipDistance = 0f;
        for (int i = 0; i < _points.Length; i++)
        {
            tipDistance = Mathf.Max(tipDistance, Vector3.Dot(_points[i].position - pivot, direction));
        }

        float innerDistance = Mathf.Max(0f, tipDistance - _innerInset * sizeScale);
        float outerDistance = tipDistance + _reach * sizeScale;

        inner = pivot + direction * innerDistance;
        outer = pivot + direction * outerDistance;
        ClampAboveGround(ref inner, ref outer, _owner.position.y + GroundLift);
    }

    // 내려찍을 때 띠가 땅속으로 들어가면 지면에서 자른다. 안쪽 끝까지 땅속이면 둘 다 지면에 붙인다.
    private static void ClampAboveGround(ref Vector3 inner, ref Vector3 outer, float groundY)
    {
        if (outer.y >= groundY)
        {
            if (inner.y < groundY)
            {
                inner = Vector3.Lerp(outer, inner, (outer.y - groundY) / (outer.y - inner.y));
            }

            return;
        }

        if (inner.y <= groundY)
        {
            inner.y = groundY;
            outer = inner;
            return;
        }

        outer = Vector3.Lerp(inner, outer, (inner.y - groundY) / (inner.y - outer.y));
    }
}
