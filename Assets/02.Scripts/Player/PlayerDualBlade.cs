using System;
using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerDualBlade : MonoBehaviour
{
    [Header("쌍검 프리팹")]
    [SerializeField] private GameObject _weaponSocketL;

    [Header("쌍검 게이지 설정값")]
    [SerializeField] private float _maxGauge = 100f;

    [SerializeField] private float _parryGaugeReward = 10f;
    [SerializeField] private float _hitGaugePenalty = 10f;
    [SerializeField] private float _maxDualBladeTime = 15f;
    [SerializeField] private float _initialDualBladeTime = 10f;

    private PlayerAnimation _playerAnimation;

    // Todo: PlayerAnimation 쪽에서 태그해시도 관리하고 IsPlayingTag도 상태만 넘겨주도록 리팩토링
    private static readonly int WeaponSwitchTagHash = Animator.StringToHash("WeaponSwitch");
    private float _gauge;
    private bool _hasEnteredWeaponSwitch;
    private float _currentDualBladeTime;
    private bool _isDualBladeState;

    public float Gauge => _gauge;
    public float MaxGauge => _maxGauge;
    public bool IsGaugeFull => _gauge >= _maxGauge;
    public bool IsDualBladeState => _isDualBladeState;
    public bool IsDualBladeTimeOver => _isDualBladeState && _currentDualBladeTime <= 0;

    public event Action<float, float> GaugeChangedEvent;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    private void Update()
    {
        if (!_isDualBladeState) return;

        _currentDualBladeTime = Mathf.Max(0f, _currentDualBladeTime - Time.deltaTime);
    }

    public void ApplyParryReward()
    {
        ChangeGauge(_parryGaugeReward);
    }

    public void ApplyHitPenalty()
    {
        ChangeGauge(-_hitGaugePenalty);
    }

    private void ChangeGauge(float amount)
    {
        float previous = _gauge;
        _gauge = Mathf.Clamp(_gauge + amount, 0f, _maxGauge);

        if (Mathf.Approximately(previous, _gauge)) return;

        GaugeChangedEvent?.Invoke(_gauge, _maxGauge);
        Debug.Log($"[PlayerDualBlade] 게이지 {amount:+0;-0} → {_gauge:0}/{_maxGauge:0}");
    }

    public void StartWeaponSwitch()
    {
        _hasEnteredWeaponSwitch = false;

        bool nextBladeState = !_isDualBladeState;

        _weaponSocketL.SetActive(nextBladeState);
        _playerAnimation.PlayWeaponSwitchAnimation(nextBladeState);

        Debug.Log($"[PlayerDualBlade.cs] - 무기 전환 애니메이션 시작");
    }

    public bool CheckWeaponSwitchFinished()
    {
        if (_playerAnimation.IsPlayingTag(WeaponSwitchTagHash))
        {
            _hasEnteredWeaponSwitch = true;
            return false;
        }

        return _hasEnteredWeaponSwitch;
    }

    public void EndWeaponSwitch()
    {
        _hasEnteredWeaponSwitch = false;
        _isDualBladeState = !_isDualBladeState;

        if (_isDualBladeState) _currentDualBladeTime = _initialDualBladeTime;
        Debug.Log($"[PlayerDualBlade.cs] - 무기 전환 애니메이션 종료");
    }
}