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

    // 매 프레임 일어나는 강공격 소모·회복을 시작과 끝에 한 번씩만 로그로 남기기 위한 값
    private bool _isChargeConsuming;
    private float _chargeConsumed;
    private bool _isRegenerating;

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

        if (!_isRegenerating)
        {
            _isRegenerating = true;
            Debug.Log($"[PlayerStamina] 회복 시작 → {_currentStamina:0.#}/{_maxStamina:0}");
        }

        ChangeStamina(_regenPerSecond * Time.deltaTime);

        if (_currentStamina < _maxStamina) return;

        _isRegenerating = false;
        Debug.Log($"[PlayerStamina] 회복 완료 → {_currentStamina:0}/{_maxStamina:0}");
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

        if (!_isChargeConsuming) return;

        Debug.Log(
            $"[PlayerStamina] 강공격 준비 종료: 총 -{_chargeConsumed:0.#} → {_currentStamina:0.#}/{_maxStamina:0}");
        _isChargeConsuming = false;
        _chargeConsumed = 0f;
    }

    public void ConsumeDash()
    {
        if (!_isInBattle)
        {
            Debug.Log("[PlayerStamina] 비전투 대시: 소모 없음");
            return;
        }

        float consumed = Consume(_dashCost);
        Debug.Log($"[PlayerStamina] 대시 -{consumed:0.#} → {_currentStamina:0.#}/{_maxStamina:0}");
    }

    public void ConsumeCharge()
    {
        if (!_isChargeConsuming)
        {
            _isChargeConsuming = true;
            Debug.Log($"[PlayerStamina] 강공격 준비 완료: 소모 시작 → {_currentStamina:0.#}/{_maxStamina:0}");
        }

        _chargeConsumed += Consume(_chargeCostPerSecond * Time.deltaTime);
    }

    public void ConsumeGuard(in DamageInfo damageInfo)
    {
        float multiplier = damageInfo.IsParryable ? _parryableGuardCostMultiplier : 1f;
        float consumed = Consume(damageInfo.Damage * multiplier);
        Debug.Log(
            $"[PlayerStamina] 가드 -{consumed:0.#} (피해 {damageInfo.Damage:0.#} × {multiplier:0.#}) → {_currentStamina:0.#}/{_maxStamina:0}");
    }

    // 실제로 줄어든 양을 돌려준다. 남은 양보다 많이 쓰면 남은 만큼만 줄어든다
    private float Consume(float amount)
    {
        float previous = _currentStamina;
        _lastUseTime = Time.time;
        _isRegenerating = false;
        ChangeStamina(-amount);

        return previous - _currentStamina;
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
        _isChargeConsuming = false;
        _chargeConsumed = 0f;
        _isRegenerating = false;

        StaminaChangedEvent?.Invoke(_currentStamina, _maxStamina);
    }
}
