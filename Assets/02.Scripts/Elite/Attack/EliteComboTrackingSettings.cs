using System;
using UnityEngine;

// 공격 중 플레이어 추적 설정. 휘두르는 중(판정 창)에는 추적하지 않고, 이전 타격이 끝난 뒤 다음 타격이 시작되기 전까지만
// 다시 조준하고 짧게 내딛는다. 투사체는 날아가는 동안 플레이어가 움직일 자리를 예측해 조준한다.
[Serializable]
public class EliteComboTrackingSettings
{
    [Tooltip("공격 중 플레이어를 추적할지. 끄면 예고 때 바라본 방향 그대로 공격한다.")]
    [SerializeField] private bool _enabled;

    [Tooltip("타격 사이에 플레이어 쪽으로 도는 속도 (도/초)")]
    [SerializeField, Min(0f)] private float _turnSpeed = 240f;

    [Tooltip("타격 한 번을 준비하는 동안 돌 수 있는 최대 각도 (도). 크게 옆으로 돌면 끝까지 따라오지 못해 회피가 의미를 가진다.")]
    [SerializeField, Range(0f, 180f)] private float _maxTurnPerHit = 60f;

    [Tooltip("타격마다 직전에 내딛는 최대 거리 (m, 타격 순서대로). 플레이어가 유지 거리보다 멀 때만 그 차이만큼 내딛는다. 비우거나 0이면 내딛지 않는다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [NonReorderable]
    [SerializeField] private float[] _lungeDistances = Array.Empty<float>();

    [Tooltip("내딛을 때 플레이어와 남겨 둘 거리 (m). 이보다 가까우면 내딛지 않는다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _keepDistance = 1.6f;

    [Tooltip("내딛는 시간 (초). 다음 타격 시작(AnimEvent_HitOn) 이만큼 전에 내딛기 시작해 타격 순간에 멈춘다.")]
    [SerializeField, Min(0.01f)] private float _lungeDuration = 0.25f;

    [Tooltip("투사체(검기·돌)를 플레이어 쪽으로 조준할지")]
    [SerializeField] private bool _aimProjectile;

    [Tooltip("투사체 예측 비율. 0이면 발사 순간 플레이어 위치, 1이면 투사체가 닿을 때 플레이어가 있을 자리를 노린다.")]
    [SerializeField, Range(0f, 1f)] private float _leadRatio = 1f;

    [Tooltip("투사체가 엘리트 정면에서 틀 수 있는 최대 각도 (도). 휘두르는 방향과 투사체 방향이 어긋나 보이지 않게 한다.")]
    [SerializeField, Range(0f, 90f)] private float _maxAimAngle = 25f;

    public bool Enabled => _enabled;
    public float TurnSpeed => _turnSpeed;
    public float MaxTurnPerHit => _maxTurnPerHit;
    public float KeepDistance => _keepDistance;
    public float LungeDuration => _lungeDuration;
    public bool AimProjectile => _aimProjectile;
    public float LeadRatio => _leadRatio;
    public float MaxAimAngle => _maxAimAngle;

    // 타격 순서에 맞는 최대 내딛기 거리. 배열보다 뒤의 타격은 내딛지 않는다.
    public float GetLungeDistance(int hitIndex)
    {
        return hitIndex >= 0 && hitIndex < _lungeDistances.Length ? Mathf.Max(0f, _lungeDistances[hitIndex]) : 0f;
    }
}
