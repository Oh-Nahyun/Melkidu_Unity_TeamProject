using System;
using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerDualBlade : MonoBehaviour
{
    [Header("쌍검 프리팹")]
    [SerializeField] private GameObject _weaponSocketL;
    [SerializeField] private GameObject _weaponSocketR;
    [SerializeField] private GameObject _weaponSocketRDualBlade;

    [Header("쌍검 게이지 설정값")]
    [SerializeField] private float _maxGauge = 100f;

    [SerializeField] private float _parryGaugeReward = 10f;
    [SerializeField] private float _attackHitGaugeReward = 1f;
    [SerializeField] private float _hitGaugePenalty = 10f;
    [SerializeField] private float _maxDualBladeTime = 15f;
    [SerializeField] private float _initialDualBladeTime = 10f;

    private PlayerAnimation _playerAnimation;

    // Todo: PlayerAnimation 쪽에서 태그해시도 관리하고 IsPlayingTag도 상태만 넘겨주도록 리팩토링
    private static readonly int WeaponSwitchTagHash = Animator.StringToHash("WeaponSwitch");
    private float _gauge;
    private bool _hasEnteredWeaponSwitch;
    private float _currentDualBladeTime;
    private bool _isDualBladeMode;

    public float Gauge => _gauge;
    public float MaxGauge => _maxGauge;
    public bool IsGaugeFull => _gauge >= _maxGauge;
    public bool IsDualBladeMode => _isDualBladeMode;
    public bool IsDualBladeTimeOver => IsDualBladeMode && _currentDualBladeTime <= 0;

    public event Action<float, float> GaugeChangedEvent;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    private void Update()
    {
        if (!IsDualBladeMode) return;

        _currentDualBladeTime = Mathf.Max(0f, _currentDualBladeTime - Time.deltaTime);
    }

    public void ApplyParryReward()
    {
        ChangeGauge(_parryGaugeReward);
    }

    // 한 번의 판정에 맞은 적 수만큼 게이지를 채운다
    public void ApplyAttackHitReward(int hitCount)
    {
        if (hitCount <= 0) return;

        ChangeGauge(_attackHitGaugeReward * hitCount);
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

        _isDualBladeMode = !_isDualBladeMode;

        _weaponSocketR.SetActive(!_isDualBladeMode);
        _weaponSocketL.SetActive(_isDualBladeMode);
        _weaponSocketRDualBlade.SetActive(_isDualBladeMode);
        if (!_isDualBladeMode) _playerAnimation.SetAnimatorControllerOfWeaponMode(false);
        _playerAnimation.PlayWeaponSwitchAnimation(_isDualBladeMode);
    }

    // 쌍검으로 바꿀 때는 전신(기본 레이어), 한손검으로 돌아올 때는 상체 레이어에서 전환 애니메이션을 재생한다
    public bool CheckWeaponSwitchFinished()
    {
        bool isPlaying = _isDualBladeMode
            ? _playerAnimation.IsPlayingTag(WeaponSwitchTagHash)
            : _playerAnimation.IsPlayingUpperBodyTag(WeaponSwitchTagHash);

        if (isPlaying)
        {
            _hasEnteredWeaponSwitch = true;
            if (_isDualBladeMode && !_playerAnimation.IsInTransition()) _playerAnimation.SetAnimatorControllerOfWeaponMode(true);
            return false;
        }

        return _hasEnteredWeaponSwitch;
    }

    public void EndWeaponSwitch()
    {
        _hasEnteredWeaponSwitch = false;
        _playerAnimation.SetAnimatorControllerOfWeaponMode(_isDualBladeMode);

        if (IsDualBladeMode) _currentDualBladeTime = _initialDualBladeTime;
    }

    public void ResetDualBlade()
    {
        _isDualBladeMode = false;
        _hasEnteredWeaponSwitch = false;
        _currentDualBladeTime = 0f;
        _gauge = 0f;

        _weaponSocketL.SetActive(false);
        _weaponSocketR.SetActive(true);
        _weaponSocketRDualBlade.SetActive(false);
        _playerAnimation.SetAnimatorControllerOfWeaponMode(false);

        GaugeChangedEvent?.Invoke(_gauge, _maxGauge);
    }
}