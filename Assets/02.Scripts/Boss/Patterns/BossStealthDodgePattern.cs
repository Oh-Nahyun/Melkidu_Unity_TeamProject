using System.Collections;
using UnityEngine;

public class BossStealthDodgePattern : BossPatternBase
{
    [Header("맵 위치 조건 : 보스 뒤쪽 장애물이 이 거리 안에 있으면 몰린 것으로 판단")]
    [SerializeField, Min(0f)] private float _cornerCheckDistance = 2.5f;

    [Header("누적 피격 조건 : 실행에 필요한 피격 횟수")]
    [SerializeField, Min(1)] private int _hitCountThreshold = 4;

    [Header("누적 피격 조건 : 이 시간 동안 맞지 않으면 피격 횟수 초기화")]
    [SerializeField, Min(0f)] private float _hitCountResetTime = 3f;

    [Header("은신 동작 시작 후 모습이 사라지기까지의 시간")]
    [SerializeField, Min(0f)] private float _vanishDelay = 1f;

    [Header("모습이 사라진 뒤 다시 나타나기까지의 시간")]
    [SerializeField, Min(0f)] private float _hiddenDuration = 1f;

    [Header("다시 나타나는 위치와 플레이어 사이의 거리")]
    [SerializeField, Min(0f)] private float _appearDistance = 6f;

    [Header("한 단계를 기다리는 최대 시간")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    /// <summary>
    /// 몰림 판단과 등장 위치 검사에 쓰는 장애물 레이어
    /// </summary>
    private static readonly int ObstacleLayerMask = (1 << Layers.Environment) | (1 << Layers.Barrier);

    /// <summary>
    /// 바닥에 걸리지 않도록 장애물 검사를 시작하는 높이
    /// </summary>
    private const float ObstacleCheckHeight = 1f;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseStealthHash = Animator.StringToHash("UseStealth");

    /// <summary>
    /// 피격 감지 및 은신 중 무적 처리를 위한 보스 체력 클래스
    /// </summary>
    private BossHealth _bossHealth;

    /// <summary>
    /// 마지막 초기화 이후 누적된 피격 횟수
    /// </summary>
    private int _hitCount;

    /// <summary>
    /// 마지막으로 맞은 시각
    /// </summary>
    private float _lastHitTime;

    public override bool IsConditional => true;

    protected override void Awake()
    {
        base.Awake();
        _bossHealth = GetComponentInParent<BossHealth>();
    }

    private void OnEnable()
    {
        if (_bossHealth == null) return;

        _bossHealth.Damaged += HandleDamaged;
    }

    private void OnDisable()
    {
        if (_bossHealth == null) return;

        _bossHealth.Damaged -= HandleDamaged;
    }

    public override bool IsTriggerConditionMet()
    {
        return HasEnoughHits() || IsCornered();
    }

    public override void ResetTriggerCondition()
    {
        _hitCount = 0;
    }

    protected override IEnumerator RunPattern()
    {
        ResetTriggerCondition();
        BossMove.Stop();
        SetInvulnerable(true);

        Animator.SetTrigger(UseStealthHash);
        yield return new WaitForSeconds(_vanishDelay);
        BossMove.EnterStealth(_appearDistance, ObstacleLayerMask, BossMove.DodgeDistance);
        yield return new WaitForSeconds(_hiddenDuration);

        BossMove.ExitStealth();
        yield return DodgeAway();
    }

    protected override void CleanUp()
    {
        Animator.ResetTrigger(UseStealthHash);

        BossMove.Stop();
        SetInvulnerable(false);
        ResetTriggerCondition();
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        if (IsRunning) return;

        if (Time.time - _lastHitTime > _hitCountResetTime)
        {
            _hitCount = 0;
        }

        _hitCount++;
        _lastHitTime = Time.time;
    }

    private bool HasEnoughHits()
    {
        if (Time.time - _lastHitTime > _hitCountResetTime) return false;

        return _hitCount >= _hitCountThreshold;
    }

    private bool IsCornered()
    {
        Transform bossTransform = BossMove.transform;
        Vector3 origin = bossTransform.position + Vector3.up * ObstacleCheckHeight;
        Vector3 backward = -bossTransform.forward;
        backward.y = 0f;

        if (backward.sqrMagnitude < Mathf.Epsilon) return false;

        return Physics.Raycast(
            origin,
            backward.normalized,
            _cornerCheckDistance,
            ObstacleLayerMask,
            QueryTriggerInteraction.Ignore
        );
    }

    private IEnumerator DodgeAway()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (!BossMove.Dodge() && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    private void SetInvulnerable(bool isInvulnerable)
    {
        if (_bossHealth == null) return;

        _bossHealth.SetInvulnerable(isInvulnerable);
    }
}
