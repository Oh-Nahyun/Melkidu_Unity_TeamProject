using System;
using UnityEngine;

// 일반 몬스터 크기 종류 하나의 설정. NormalMonsterStat의 크기 종류 표에 한 줄씩 들어간다.
// 몬스터가 풀에서 나올 때마다 표에서 가중치에 따라 하나를 골라 스케일과 배율을 적용한다(NormalMonster 담당).
// 공격 거리는 배율을 따로 두지 않고 기준 스케일(프리팹 스케일)에 대한 비율로 함께 늘고 준다.
[Serializable]
public struct NormalMonsterSizeVariant
{
    [Tooltip("몬스터 루트 스케일")]
    [SerializeField, Min(0.01f)]
    private float _scale;

    [Tooltip("나올 확률 가중치. 모든 종류의 가중치 합에 대한 비율로 뽑는다. 0이면 나오지 않는다")]
    [SerializeField, Min(0f)]
    private float _weight;

    [Tooltip("최대 체력 배율")]
    [SerializeField, Min(0f)]
    private float _healthMultiplier;

    [Tooltip("공격력 배율")]
    [SerializeField, Min(0f)]
    private float _damageMultiplier;

    [Tooltip("걷기·달리기 속도 배율. 맴돌기 속도에는 적용하지 않는다")]
    [SerializeField, Min(0f)]
    private float _speedMultiplier;

    public NormalMonsterSizeVariant(
        float scale,
        float weight,
        float healthMultiplier,
        float damageMultiplier,
        float speedMultiplier
    )
    {
        _scale = scale;
        _weight = weight;
        _healthMultiplier = healthMultiplier;
        _damageMultiplier = damageMultiplier;
        _speedMultiplier = speedMultiplier;
    }

    public float Scale => _scale;
    public float Weight => _weight;
    public float HealthMultiplier => _healthMultiplier;
    public float DamageMultiplier => _damageMultiplier;
    public float SpeedMultiplier => _speedMultiplier;
}
