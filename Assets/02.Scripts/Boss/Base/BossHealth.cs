using System;
using UnityEngine;

public class BossHealth : MonoBehaviour, IDamageable
{
    [Header("최대 체력")]
    [SerializeField, Min(1f)] private float _maxHealth = 1000f;

    public float MaxHealth => _maxHealth;

    [Header("2페이즈로 전환하는 체력 비율")]
    [SerializeField, Range(0f, 1f)] private float _phaseTransitionHealthRatio = 0.5f;

    /// <summary>
    /// 보스 현재 체력
    /// </summary>
    private float _currentHealth;

    public float CurrentHealth => _currentHealth;
    public bool IsDead => _currentHealth <= 0f;

    /// <summary>
    /// 무적 여부 확인용 변수
    /// </summary>
    private bool _isInvulnerable;

    /// <summary>
    /// 2페이즈 전환 기준에 이미 도달했는지 확인용 변수
    /// </summary>
    private bool _hasReachedPhaseThreshold;

    /// <summary>
    /// 체력이 바뀌었을 때 현재 체력과 최대 체력을 넘기는 액션
    /// </summary>
    public event Action<float, float> HealthChanged;

    /// <summary>
    /// 피해를 받았을 때 데미지 데이터를 넘기는 액션
    /// </summary>
    public event Action<DamageInfo> Damaged;

    /// <summary>
    /// 체력이 2페이즈 전환 기준 이하로 처음 내려갔을 때 발생할 액션
    /// </summary>
    public event Action PhaseThresholdReached;

    /// <summary>
    /// 체력이 0이 되었을 때 발생할 액션
    /// </summary>
    public event Action Died;

    private void Awake()
    {
        _currentHealth = _maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (IsDead || _isInvulnerable) return;
        if (damageInfo.Damage <= 0f) return;

        _currentHealth = Mathf.Max(0f, _currentHealth - damageInfo.Damage);

        Damaged?.Invoke(damageInfo);
        HealthChanged?.Invoke(_currentHealth, _maxHealth);

        if (IsDead)
        {
            Died?.Invoke();
            return;
        }

        CheckPhaseThreshold();
    }

    public void SetInvulnerable(bool isInvulnerable)
    {
        _isInvulnerable = isInvulnerable;
    }

    private void CheckPhaseThreshold()
    {
        if (_hasReachedPhaseThreshold) return;
        if (_currentHealth > _maxHealth * _phaseTransitionHealthRatio) return;

        _hasReachedPhaseThreshold = true;
        PhaseThresholdReached?.Invoke();
    }
}