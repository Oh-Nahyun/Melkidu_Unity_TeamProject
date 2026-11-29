using System;
using UnityEngine;

public class PlayerStamina : MonoBehaviour
{
    [SerializeField] private float _maxStamina = 100f;

    [Header("회복 설정값")]
    [SerializeField] private float _regenDelay = 1f;
    [SerializeField] private float _regenPerSecond = 30f;

    [Header("소모 설정값")]
    [SerializeField] private float _dashCost = 25f;
    [SerializeField] private float _chargeCostPerSecond = 20f;
    [SerializeField] private float _parryableGuardCostMultiplier = 3f;

    private float _currentStamina;
    private float _lastUseTime = float.NegativeInfinity;
    private bool _isHolding;
    private bool _isInBattle;

    public float CurrentStamina => _currentStamina;
    public float MaxStamina => _maxStamina;
    public bool IsEmpty => _currentStamina <= 0f;
    public bool CanDash => !_isInBattle || !IsEmpty;

    public event Action<float, float> StaminaChangedEvent;

    private void Awake()
    {
        _currentStamina = _maxStamina;
    }

    private void Update()
    {
        if (_isHolding || _currentStamina >= _maxStamina) return;
        if (Time.time - _lastUseTime < _regenDelay) return;

        ChangeStamina(_regenPerSecond * Time.deltaTime);
    }

    public void SetInBattle(bool isInBattle)
    {
        _isInBattle = isInBattle;
    }

    public void BeginHold()
    {
        _isHolding = true;
    }

    // 회복 대기 시간은 실제로 쓴 시각부터 센다. 쓰지 않고 가드·강공격 준비만 풀었으면 바로 회복한다
    public void EndHold()
    {
        _isHolding = false;
    }

    public void ConsumeDash()
    {
        if (!_isInBattle) return;

        Consume(_dashCost);
    }

    public void ConsumeCharge()
    {
        Consume(_chargeCostPerSecond * Time.deltaTime);
    }

    public void ConsumeGuard(in DamageInfo damageInfo)
    {
        float multiplier = damageInfo.IsParryable ? _parryableGuardCostMultiplier : 1f;
        Consume(damageInfo.Damage * multiplier);
    }

    // 남은 양보다 많이 쓰면 남은 만큼만 줄어든다
    private void Consume(float amount)
    {
        _lastUseTime = Time.time;
        ChangeStamina(-amount);
    }

    private void ChangeStamina(float amount)
    {
        float previous = _currentStamina;
        _currentStamina = Mathf.Clamp(_currentStamina + amount, 0f, _maxStamina);

        if (Mathf.Approximately(previous, _currentStamina)) return;

        StaminaChangedEvent?.Invoke(_currentStamina, _maxStamina);
    }

    public void ResetStamina()
    {
        _currentStamina = _maxStamina;
        _isHolding = false;
        _lastUseTime = float.NegativeInfinity;

        StaminaChangedEvent?.Invoke(_currentStamina, _maxStamina);
    }
}
