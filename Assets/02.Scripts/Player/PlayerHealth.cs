using System;
using UnityEngine;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    [SerializeField] private float _maxHealth = 100f;

    [Header("피격 설정값")]
    [SerializeField] private float _guardDamageRatio = 0.4f;

    [Header("패링 설정값")]
    [SerializeField] private float _parryGrayHealthRecovery = 10f;

    [Header("무적 시간 설정값")]
    [SerializeField] private float _hitInvincibleDuration = 0.5f;
    [SerializeField] private float _parryInvincibleDuration = 0.3f;
    [SerializeField] private float _weaponSwitchInvincibleDuration = 0.6f;
    [SerializeField] private float _dashInvincibleDuration = 0.3f;
    [SerializeField] private float _reviveInvincibleDuration = 1f;

    private float _currentHealth;
    private float _grayHealth;
    private float _invincibleUntil;
    private float _dashInvincibleUntil;

    public float CurrentHealth => _currentHealth;
    public float GrayHealth => _grayHealth;
    public float MaxHealth => _maxHealth;
    public bool IsDead => _currentHealth <= 0f;
    public bool IsInvincible => Time.time < _invincibleUntil;
    private bool IsDashInvincible => Time.time < _dashInvincibleUntil;

    public event Action<DamageInfo> DamageReceivedEvent;
    public event Action<float, float, float> HealthChangedEvent;
    public event Action DiedEvent;

    private void Awake()
    {
        _currentHealth = _maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (IsDead || IsInvincible) return;
        if (IsDashInvincible && !damageInfo.IgnoresDashInvincibility) return;

        DamageReceivedEvent?.Invoke(damageInfo);
    }

    private void SetInvincible(float duration)
    {
        _invincibleUntil = Mathf.Max(_invincibleUntil, Time.time + duration);
    }

    private void ReduceHealth(float damage)
    {
        _currentHealth = Mathf.Max(0f, _currentHealth - damage);
        HealthChangedEvent?.Invoke(_currentHealth, _grayHealth, _maxHealth);

        if (IsDead) DiedEvent?.Invoke();
    }

    public void ApplyDamage(in DamageInfo damageInfo)
    {
        if (IsDead) return;

        _grayHealth = 0f;
        ReduceHealth(damageInfo.Damage);
        SetInvincible(_hitInvincibleDuration);
        Debug.Log(
            $"[PlayerHealth] 피격 -{damageInfo.Damage:0} → HP {_currentHealth:0}/{_maxHealth:0} (회색 {_grayHealth:0})");
    }

    public void ApplyGuardedDamage(in DamageInfo damageInfo)
    {
        if (IsDead) return;

        float damage = Mathf.Min(damageInfo.Damage * _guardDamageRatio, _currentHealth);
        _grayHealth = Mathf.Min(_grayHealth + damage, _maxHealth);
        ReduceHealth(damage);
        Debug.Log($"[PlayerHealth] 가드 -{damage:0.#} → HP {_currentHealth:0.#}/{_maxHealth:0} (회색 {_grayHealth:0.#})");
    }

    public void ApplyParryReward()
    {
        if (IsDead) return;

        SetInvincible(_parryInvincibleDuration);

        float recovered = Mathf.Min(_parryGrayHealthRecovery, _grayHealth);
        if (recovered <= 0f) return;

        _grayHealth -= recovered;
        _currentHealth = Mathf.Min(_maxHealth, _currentHealth + recovered);
        HealthChangedEvent?.Invoke(_currentHealth, _grayHealth, _maxHealth);
        Debug.Log(
            $"[PlayerHealth] 패링 회복 +{recovered:0.#} → HP {_currentHealth:0.#}/{_maxHealth:0} (회색 {_grayHealth:0.#})");
    }

    public void ApplyWeaponSwitchInvincible()
    {
        if (IsDead) return;

        SetInvincible(_weaponSwitchInvincibleDuration);
    }

    public void ApplyDashInvincible()
    {
        if (IsDead) return;

        _dashInvincibleUntil = Time.time + _dashInvincibleDuration;
    }

    public void Revive()
    {
        _currentHealth = _maxHealth;
        _grayHealth = 0f;
        _invincibleUntil = 0f;
        _dashInvincibleUntil = 0f;
        SetInvincible(_reviveInvincibleDuration);

        HealthChangedEvent?.Invoke(_currentHealth, _grayHealth, _maxHealth);
    }
}