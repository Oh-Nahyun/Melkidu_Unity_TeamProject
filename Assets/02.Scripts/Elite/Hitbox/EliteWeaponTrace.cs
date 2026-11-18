using System;
using System.Collections.Generic;
using UnityEngine;

// 낫 궤적 판정. 엘리트가 커서 낫이 머리 위로 지나가므로, 낫이 지나간 자리에서 지면까지 내린 세로 막으로 검사한다.
public class EliteWeaponTrace
{
    private const int MaxHitsPerSample = 8;

    // 이보다 짧게 움직인 표본은 진행 방향을 정할 수 없어 회전 없는 상자로 검사한다.
    private const float MinTravelSqr = 0.0001f;

    private const float MinSizeScale = 0.01f;

    private readonly Transform _owner;
    private readonly Transform[] _points;

    // 낫이 닿은 대상에 피해를 넣는 곳. EliteAttack 이 맞는 순간을 한 프레임 보류했다가 넣는다(EliteHitQueue).
    private readonly Action<IDamageable, DamageInfo> _deliver;

    private readonly float _baseRadius;
    private readonly float _baseMaxHeight;
    private readonly float _baseGroundMargin;

    private readonly int[] _segmentSteps;

    private readonly Collider[] _hits = new Collider[MaxHitsPerSample];
    private readonly List<Collider> _checked = new List<Collider>();
    private readonly List<IDamageable> _damaged = new List<IDamageable>();

    private Vector3[] _previous;
    private Vector3[] _current;
    private float _damage;
    private bool _ignoresDashInvincibility;
    private KnockbackType _knockback;

    // 빨간 예고(패링 가능) 공격인지. 플레이어가 가드로 막을 때 스태미나를 더 소모한다.
    private bool _isParryable;
    private LayerMask _targetMask;
    private bool _hasPrevious;

    private float _sizeScale;

    public bool IsActive { get; private set; }

    // 같은 타격의 마무리 범위 판정과 공유한다. Begin 에서 비워진다.
    public List<IDamageable> DamagedThisWindow => _damaged;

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
        float sizeScale,
        Action<IDamageable, DamageInfo> deliver
    )
    {
        _owner = owner;
        _deliver = deliver;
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
            float length = Vector3.Distance(_points[i].position, _points[i + 1].position);
            _segmentSteps[i] = Mathf.Max(1, Mathf.CeilToInt(length / Radius));
            sampleCount += _segmentSteps[i];
        }

        _previous = new Vector3[sampleCount];
        _current = new Vector3[sampleCount];
    }

    public void Begin(EliteAttackData attack, LayerMask targetMask)
    {
        if (!IsUsable || attack == null)
        {
            return;
        }

        _damage = attack.Damage;
        _ignoresDashInvincibility = attack.IsHeavy;
        _knockback = attack.Knockback;
        _isParryable = attack.Parryable;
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

    // 애니메이터가 뼈대를 움직인 뒤(LateUpdate)에 호출해야 한다.
    public bool Tick(float sizeScale)
    {
        if (!IsActive)
        {
            return false;
        }

        _sizeScale = Mathf.Max(MinSizeScale, sizeScale);

        Sample(_current);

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

    private bool Sweep(Vector3 from, Vector3 to, float groundY)
    {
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
        _deliver(damageable, new DamageInfo(
            _damage, hit.bounds.center, direction, false, _ignoresDashInvincibility, _knockback, _isParryable));
        return true;
    }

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
