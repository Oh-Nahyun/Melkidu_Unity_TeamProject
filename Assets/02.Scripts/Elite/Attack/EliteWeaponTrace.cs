using System.Collections.Generic;
using UnityEngine;

// 낫 궤적 판정.
// 판정 창이 열려 있는 동안 낫 위의 기준점들이 지나간 자리를 프레임마다 훑어, 그 자리에 있는 대상을 한 번씩 맞힌다.
// 엘리트가 커서 낫이 플레이어 머리 위로 지나가므로, 낫이 지나간 자리에서 지면까지 내린 세로 막으로 검사한다.
public class EliteWeaponTrace
{
    // 표본 하나가 한 프레임에 찾을 수 있는 콜라이더 수.
    private const int MaxHitsPerSample = 8;

    // 이보다 짧게 움직인 표본은 진행 방향을 정할 수 없어 회전 없는 상자로 검사한다.
    private const float MinTravelSqr = 0.0001f;

    // 크기 배율이 0 이하로 들어와 판정 두께가 사라지는 것을 막는 하한.
    private const float MinSizeScale = 0.01f;

    private readonly Transform _owner;
    private readonly Transform[] _points;

    // 두께·높이 제한·지면 여유는 엘리트 크기 1 기준 값이다. 검사할 때 크기 배율(_sizeScale)을 곱한다.
    private readonly float _baseRadius;
    private readonly float _baseMaxHeight;
    private readonly float _baseGroundMargin;

    // 기준점 사이를 판정 두께 간격으로 나눈 표본 수. 구간마다 몇 칸으로 나눴는지 기억한다.
    private readonly int[] _segmentSteps;

    private readonly Collider[] _hits = new Collider[MaxHitsPerSample];
    private readonly List<Collider> _checked = new List<Collider>();
    private readonly List<IDamageable> _damaged = new List<IDamageable>();

    private Vector3[] _previous;
    private Vector3[] _current;
    private float _damage;
    private bool _ignoresDashInvincibility;
    private KnockbackType _knockback;
    private LayerMask _targetMask;
    private bool _hasPrevious;

    // 이번 검사에 쓰는 엘리트 크기 배율. Tick 마다 갱신하므로 공격 도중 크기가 바뀌어도 따라간다.
    private float _sizeScale;

    public bool IsActive { get; private set; }

    // 이번 판정 창에서 맞힌 대상. 같은 타격의 범위 판정(마무리 타격)과 공유해 한 대상이 두 번 맞지 않게 한다.
    // 판정 창이 열릴 때(Begin) 비워진다.
    public List<IDamageable> DamagedThisWindow => _damaged;

    // 기준점이 하나도 없으면 궤적을 만들 수 없다.
    public bool IsUsable => _points.Length > 0;

    private float Radius => _baseRadius * _sizeScale;
    private float MaxHeight => _baseMaxHeight * _sizeScale;
    private float GroundMargin => _baseGroundMargin * _sizeScale;

    public EliteWeaponTrace(
        Transform owner,
        Transform[] points,
        float radius,
        float maxHeight,
        float groundMargin,
        float sizeScale
    )
    {
        _owner = owner;
        _points = CollectValidPoints(points);
        _baseRadius = Mathf.Max(0.05f, radius);
        _baseMaxHeight = maxHeight;
        _baseGroundMargin = Mathf.Max(0f, groundMargin);
        _sizeScale = Mathf.Max(MinSizeScale, sizeScale);

        _segmentSteps = new int[Mathf.Max(0, _points.Length - 1)];
        int sampleCount = _points.Length > 0 ? 1 : 0;

        for (int i = 0; i < _segmentSteps.Length; i++)
        {
            // 표본 간격이 판정 두께보다 넓으면 표본 사이로 대상이 빠져나간다.
            // 기준점은 낫의 뼈대라 엘리트와 같이 커지고 두께도 같은 배율로 커지므로, 여기서 정한 칸 수는 크기가 바뀌어도 유효하다.
            float length = Vector3.Distance(_points[i].position, _points[i + 1].position);
            _segmentSteps[i] = Mathf.Max(1, Mathf.CeilToInt(length / Radius));
            sampleCount += _segmentSteps[i];
        }

        _previous = new Vector3[sampleCount];
        _current = new Vector3[sampleCount];
    }

    // 판정 창이 열릴 때 호출한다. 이전 타격에서 맞힌 대상 기록을 지운다.
    public void Begin(EliteAttackData attack, LayerMask targetMask)
    {
        if (!IsUsable || attack == null)
        {
            return;
        }

        _damage = attack.Damage;
        _ignoresDashInvincibility = attack.IsHeavy;
        _knockback = attack.Knockback;
        _targetMask = targetMask;
        _checked.Clear();
        _damaged.Clear();
        _hasPrevious = false;
        IsActive = true;
    }

    public void End()
    {
        IsActive = false;
    }

    // 지난 프레임부터 이번 프레임까지 낫이 지나간 자리를 검사한다. 새로 맞힌 대상이 있으면 true.
    // 애니메이터가 뼈대를 움직인 뒤(LateUpdate)에 호출해야 한다. sizeScale 은 지금의 엘리트 크기 배율이다.
    public bool Tick(float sizeScale)
    {
        if (!IsActive)
        {
            return false;
        }

        _sizeScale = Mathf.Max(MinSizeScale, sizeScale);

        Sample(_current);

        // 첫 프레임은 지나온 자리가 없으므로 지금 자리만 검사한다.
        if (!_hasPrevious)
        {
            _current.CopyTo(_previous, 0);
            _hasPrevious = true;
        }

        float groundY = _owner.position.y;
        bool hitAny = false;

        for (int i = 0; i < _current.Length; i++)
        {
            if (Sweep(_previous[i], _current[i], groundY))
            {
                hitAny = true;
            }
        }

        (_previous, _current) = (_current, _previous);
        return hitAny;
    }

    // 기준점을 잇는 선 위에 표본을 판정 두께 간격으로 놓는다.
    private void Sample(Vector3[] buffer)
    {
        int index = 0;
        buffer[index++] = _points[0].position;

        for (int i = 0; i < _segmentSteps.Length; i++)
        {
            Vector3 start = _points[i].position;
            Vector3 end = _points[i + 1].position;
            int steps = _segmentSteps[i];

            for (int step = 1; step <= steps; step++)
            {
                buffer[index++] = Vector3.Lerp(start, end, (float)step / steps);
            }
        }
    }

    // 표본 하나가 from 에서 to 로 지나간 자리. 그 자리에서 지면 아래 여유까지 내린 상자 안의 대상을 맞힌다.
    private bool Sweep(Vector3 from, Vector3 to, float groundY)
    {
        // 머리 위로 높이 들어 올린 구간은 판정하지 않는다.
        if (Mathf.Min(from.y, to.y) - groundY > MaxHeight)
        {
            return false;
        }

        Vector3 travel = to - from;
        travel.y = 0f;
        float distance = travel.magnitude;

        float radius = Radius;
        float bottom = groundY - GroundMargin;
        float top = Mathf.Max(Mathf.Max(from.y, to.y), groundY) + radius;

        Vector3 center = (from + to) * 0.5f;
        center.y = (top + bottom) * 0.5f;

        var halfExtents = new Vector3(radius, (top - bottom) * 0.5f, distance * 0.5f + radius);
        Quaternion orientation = distance * distance > MinTravelSqr
            ? Quaternion.LookRotation(travel)
            : Quaternion.identity;

        int count = Physics.OverlapBoxNonAlloc(
            center, halfExtents, _hits, orientation, _targetMask, QueryTriggerInteraction.Ignore);

        Vector3 direction = distance * distance > MinTravelSqr ? travel / distance : _owner.forward;
        bool hitAny = false;

        for (int i = 0; i < count; i++)
        {
            if (TryDamage(_hits[i], direction))
            {
                hitAny = true;
            }
        }

        return hitAny;
    }

    // 한 판정 창에서 같은 대상은 한 번만 맞는다.
    private bool TryDamage(Collider hit, Vector3 direction)
    {
        if (_checked.Contains(hit))
        {
            return false;
        }

        _checked.Add(hit);

        IDamageable damageable = hit.GetComponentInParent<IDamageable>();
        if (damageable == null || _damaged.Contains(damageable))
        {
            return false;
        }

        _damaged.Add(damageable);
        damageable.TakeDamage(new DamageInfo(
            _damage, hit.bounds.center, direction, false, _ignoresDashInvincibility, _knockback));
        return true;
    }

    // 인스펙터에서 비어 있는 칸은 건너뛴다.
    private static Transform[] CollectValidPoints(Transform[] points)
    {
        var valid = new List<Transform>();

        if (points != null)
        {
            foreach (Transform point in points)
            {
                if (point != null)
                {
                    valid.Add(point);
                }
            }
        }

        return valid.ToArray();
    }
}
