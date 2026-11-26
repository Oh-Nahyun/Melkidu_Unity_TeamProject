using UnityEngine;

// 공격 중 플레이어 추적. 타격 시각표를 보고 이전 타격이 끝난 뒤부터 다음 타격이 시작되기 전까지만 다시 조준하고 짧게 내딛는다.
// 휘두르는 중(판정 창)에는 움직이지 않으므로 패링 타이밍(낫 끝 번쩍임)은 그대로다. 투사체는 플레이어가 움직일 자리를 예측해 조준한다.
public class EliteComboTracker
{
    // 플레이어 속도를 따라가는 빠르기 (초당). 클수록 최근 움직임을 빨리 반영한다.
    private const float VelocitySmoothing = 10f;

    // 내딛기 곡선(1 - (1 - t)^2)의 시작 기울기. 이 곡선에서 가장 빠른 속도다.
    private const float EaseOutStartSlope = 2f;

    // 이보다 짧은 방향은 무시한다 (제곱 길이).
    private const float MinDirectionSqr = 0.0001f;

    private readonly EliteRig _rig;
    private readonly EliteAttackStates _states;
    private readonly EliteHitTimeline _timeline;
    private readonly float _rageMultiplier;
    private readonly float _parriedMultiplier;

    private Transform _target;
    private bool _isActive;

    // 트리거만 넣은 프레임과 공격이 끝난 뒤를 구분한다.
    private bool _hasEnteredState;

    // 격노·패링에 따른 회전·내딛기 배율
    private float _strength;
    private bool _wasParried;

    // 지금 준비 중인 타격 순서와 그 타격에 남은 회전 각도
    private int _preparingHitIndex;
    private float _turnBudget;

    private bool _lungeStarted;
    private float _lungeDistance;
    private float _lungeDuration;
    private float _lungeElapsed;
    private float _lungeTravelled;

    private Vector3 _targetVelocity;
    private Vector3 _lastTargetPosition;

    // 이번 공격의 추적 대상. 추적하지 않는 공격이면 null. 투사체 유도도 이 대상을 쫓는다.
    public Transform Target => _target;

    // 기즈모로 보여 줄 마지막 투사체 조준 지점
    public bool HasAimPoint { get; private set; }
    public Vector3 LastAimPoint { get; private set; }

    public EliteComboTracker(
        EliteRig rig,
        EliteAttackStates states,
        EliteHitTimeline timeline,
        float rageMultiplier,
        float parriedMultiplier
    )
    {
        _rig = rig;
        _states = states;
        _timeline = timeline;
        _rageMultiplier = rageMultiplier;
        _parriedMultiplier = parriedMultiplier;
    }

    // target 이 null 이면 추적하지 않는다.
    public void Begin(Transform target, bool isRaging)
    {
        _target = target;
        _isActive = target != null;
        _hasEnteredState = false;
        _strength = isRaging ? _rageMultiplier : 1f;
        _wasParried = false;
        _preparingHitIndex = -1;
        _lungeStarted = false;
        _targetVelocity = Vector3.zero;
        HasAimPoint = false;

        if (target != null)
        {
            _lastTargetPosition = target.position;
        }
    }

    public void Stop()
    {
        _isActive = false;
    }

    // 패링당하면 남은 타격은 약하게 추적한다. 패링 성공의 보상이 줄지 않게 하기 위해서다.
    public void NotifyParried()
    {
        if (_wasParried)
            return;

        _wasParried = true;
        _strength *= _parriedMultiplier;
    }

    public void Tick()
    {
        if (!_isActive)
            return;

        if (_rig.IsDead || _target == null)
        {
            _isActive = false;
            return;
        }

        UpdateTargetVelocity();

        EliteAttackData attack = _states.Resolve(out int stateHash);
        if (attack == null)
        {
            // 공격 상태에 들어갔다가 나왔으면 끝난 공격이다. 아직 들어가기 전이면 기다린다.
            if (_hasEnteredState)
            {
                _isActive = false;
            }

            return;
        }

        _hasEnteredState = true;

        EliteComboTrackingSettings settings = attack.Tracking;
        if (settings == null || !settings.Enabled)
            return;

        if (!_timeline.TryGetPlayback(
                stateHash, out float[] hitTimes, out float[] offTimes, out float now, out float playbackSpeed))
        {
            return;
        }

        int nextHit = FindNextHit(hitTimes, now);
        if (nextHit < 0)
            return;

        // 직전 타격의 판정 창이 아직 열려 있으면 휘두르는 중이다.
        if (nextHit > 0 && now < offTimes[nextHit - 1])
            return;

        if (nextHit != _preparingHitIndex)
        {
            _preparingHitIndex = nextHit;
            _turnBudget = settings.MaxTurnPerHit * _strength;
            _lungeStarted = false;
        }

        Vector3 toTarget = _target.position - _rig.transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < MinDirectionSqr)
            return;

        float timeToHit = (hitTimes[nextHit] - now) / playbackSpeed;
        Turn(settings, toTarget);
        Lunge(settings, nextHit, timeToHit, toTarget);
    }

    // 투사체 방향. 조준하지 않는 공격이거나 대상이 없으면 baseDirection 을 그대로 돌려준다.
    // 수평 방향만 플레이어 쪽(예측한 자리)으로 틀고, 기울기(위아래)는 원래 방향을 지킨다.
    public Vector3 GetProjectileDirection(EliteAttackData attack, Vector3 origin, Vector3 baseDirection)
    {
        EliteComboTrackingSettings settings = attack.Tracking;
        if (_target == null || settings == null || !settings.Enabled || !settings.AimProjectile)
            return baseDirection;

        Vector3 predicted = PredictTargetPosition(attack, origin, settings.LeadRatio);
        Vector3 aim = predicted - origin;
        aim.y = 0f;

        Vector3 forward = _rig.transform.forward;
        forward.y = 0f;
        if (aim.sqrMagnitude < MinDirectionSqr || forward.sqrMagnitude < MinDirectionSqr)
            return baseDirection;

        float angle = Mathf.Clamp(Vector3.SignedAngle(forward, aim, Vector3.up), -settings.MaxAimAngle, settings.MaxAimAngle);
        Vector3 flatDirection = Quaternion.AngleAxis(angle, Vector3.up) * forward.normalized;

        LastAimPoint = predicted;
        HasAimPoint = true;

        Vector3 baseFlat = baseDirection;
        baseFlat.y = 0f;
        float horizontal = baseFlat.magnitude;
        if (horizontal < Mathf.Epsilon)
            return flatDirection;

        return (flatDirection * horizontal + Vector3.up * baseDirection.y).normalized;
    }

    private void Turn(EliteComboTrackingSettings settings, Vector3 toTarget)
    {
        if (_turnBudget <= 0f)
            return;

        float maxStep = Mathf.Min(settings.TurnSpeed * _strength * Time.deltaTime, _turnBudget);
        _turnBudget -= _rig.Motor.RotateToward(toTarget, maxStep);
    }

    // 다음 타격 직전에 내딛기 시작해 타격 순간에 멈춘다. 처음은 빠르고 끝은 부드럽게 줄어든다.
    // 내딛는 동안 플레이어가 더 물러나면 최대 거리까지 따라가고, 유지 거리 안으로는 들어가지 않는다.
    private void Lunge(EliteComboTrackingSettings settings, int hitIndex, float timeToHit, Vector3 toTarget)
    {
        float sizeScale = _rig.SizeScale;

        if (!_lungeStarted)
        {
            float maxDistance = settings.GetLungeDistance(hitIndex) * _strength * sizeScale;
            if (maxDistance <= 0f || timeToHit > settings.LungeDuration)
                return;

            _lungeStarted = true;
            _lungeDistance = maxDistance;
            _lungeDuration = Mathf.Max(Mathf.Epsilon, Mathf.Min(settings.LungeDuration, timeToHit));
            _lungeElapsed = 0f;
            _lungeTravelled = 0f;
        }

        if (_lungeTravelled >= _lungeDistance)
            return;

        float deltaTime = Time.deltaTime;
        _lungeElapsed += deltaTime;
        float progress = Mathf.Clamp01(_lungeElapsed / _lungeDuration);
        float eased = 1f - (1f - progress) * (1f - progress);

        // 곡선이 허락한 누적 거리까지, 한 프레임에는 곡선의 가장 빠른 속도까지만 간다. 막혀 있다 풀려도 한 번에 튀지 않는다.
        float allowed = _lungeDistance * eased - _lungeTravelled;
        float maxFrameStep = _lungeDistance * EaseOutStartSlope * deltaTime / _lungeDuration;
        float room = toTarget.magnitude - settings.KeepDistance * sizeScale;
        float step = Mathf.Min(allowed, maxFrameStep, room);
        if (step <= 0f)
            return;

        _rig.Motor.Step(toTarget.normalized * step);
        _lungeTravelled += step;
    }

    // 투사체가 닿을 때 플레이어가 있을 자리. 날아가는 시간을 한 번 더 고쳐 계산해 먼 대상도 맞춘다.
    private Vector3 PredictTargetPosition(EliteAttackData attack, Vector3 origin, float leadRatio)
    {
        Vector3 target = _target.position;
        if (leadRatio <= 0f || attack.ProjectileSpeed <= 0f)
            return target;

        Vector3 velocity = _targetVelocity;
        velocity.y = 0f;

        Vector3 predicted = target;
        for (int i = 0; i < 2; i++)
        {
            Vector3 toPredicted = predicted - origin;
            toPredicted.y = 0f;
            float travelTime = toPredicted.magnitude / attack.ProjectileSpeed;
            predicted = target + velocity * (travelTime * leadRatio);
        }

        return predicted;
    }

    private void UpdateTargetVelocity()
    {
        float deltaTime = Time.deltaTime;
        Vector3 position = _target.position;
        if (deltaTime > 0f)
        {
            Vector3 velocity = (position - _lastTargetPosition) / deltaTime;
            float blend = 1f - Mathf.Exp(-VelocitySmoothing * deltaTime);
            _targetVelocity = Vector3.Lerp(_targetVelocity, velocity, blend);
        }

        _lastTargetPosition = position;
    }

    // 아직 시작하지 않은 첫 타격 순서. 모두 시작했으면 -1.
    private static int FindNextHit(float[] hitTimes, float now)
    {
        for (int i = 0; i < hitTimes.Length; i++)
        {
            if (hitTimes[i] > now)
                return i;
        }

        return -1;
    }
}
