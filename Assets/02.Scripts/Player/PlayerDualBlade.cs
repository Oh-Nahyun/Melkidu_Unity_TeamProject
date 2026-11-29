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
    [SerializeField] private float _gaugePerSecond = 10f;

    [Header("쌍검 게이지 증감값")]
    [SerializeField] private float _normalParryGaugeReward = 15f;
    [SerializeField] private float _eliteParryGaugeReward = 10f;
    [SerializeField] private float _dualBladeParryGaugeReward = 20f;
    [SerializeField] private float _normalKillGaugeReward = 5f;
    [SerializeField] private float _eliteKillGaugeReward = 20f;
    [SerializeField] private float _bossKillGaugeReward = 20f;
    [SerializeField] private float _attackHitGaugeReward = 1f;
    [SerializeField] private float _hitGaugePenalty = 10f;

    private PlayerAnimation _playerAnimation;

    // Todo: PlayerAnimation 쪽에서 태그해시도 관리하고 IsPlayingTag도 상태만 넘겨주도록 리팩토링
    private static readonly int WeaponSwitchTagHash = Animator.StringToHash("WeaponSwitch");
    private float _gauge;
    private bool _hasEnteredWeaponSwitch;
    private bool _isDualBladeMode;

    public float Gauge => _gauge;
    public float MaxGauge => _maxGauge;
    public bool IsGaugeFull => _gauge >= _maxGauge;
    public bool IsDualBladeMode => _isDualBladeMode;
    public bool IsDualBladeTimeOver => IsDualBladeMode && _gauge <= 0;
    public float DualBladeRemainingTime => _gauge / _gaugePerSecond;

    public event Action<float, float> GaugeChangedEvent;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    private void OnEnable()
    {
        KillBroadcaster.EnemyKilled += OnEnemyKilled;
    }

    private void OnDisable()
    {
        KillBroadcaster.EnemyKilled -= OnEnemyKilled;
    }

    private void Update()
    {
        if (!IsDualBladeMode) return;

        SetGauge(_gauge - _gaugePerSecond * Time.deltaTime, false);
    }

    public void ApplyParryReward(EnemyTier tier)
    {
        if (_isDualBladeMode)
        {
            ChangeGauge(_dualBladeParryGaugeReward);
            return;
        }

        ChangeGauge(tier == EnemyTier.Normal ? _normalParryGaugeReward : _eliteParryGaugeReward);
    }

    private void OnEnemyKilled(EnemyTier tier)
    {
        float reward = tier switch
        {
            EnemyTier.Normal => _normalKillGaugeReward,
            EnemyTier.Elite => _eliteKillGaugeReward,
            EnemyTier.Boss => _bossKillGaugeReward,
            _ => 0f,
        };

        ChangeGauge(reward);
    }

    // 한 번의 판정에 맞은 적 수만큼 게이지를 채운다
    public void ApplyAttackHitReward(int hitCount)
    {
        if (hitCount <= 0) return;

        ChangeGauge(_attackHitGaugeReward * hitCount);
    }

    public void ApplyHitPenalty()
    {
        // 한손검으로 게이지를 가득 채운 상태는 피격으로 잃지 않는다
        if (!_isDualBladeMode && IsGaugeFull) return;

        ChangeGauge(-_hitGaugePenalty);
    }

    private void ChangeGauge(float amount)
    {
        SetGauge(_gauge + amount);
    }

    private void SetGauge(float value, bool debug = true)
    {
        float previous = _gauge;
        _gauge = Mathf.Clamp(value, 0f, _maxGauge);

        if (Mathf.Approximately(previous, _gauge)) return;

        GaugeChangedEvent?.Invoke(_gauge, _maxGauge);
        if (debug) Debug.Log($"[PlayerDualBlade] 게이지 {_gauge - previous:+0;-0} → {_gauge:0}/{_maxGauge:0}");
    }

    public void StartWeaponSwitch()
    {
        _hasEnteredWeaponSwitch = false;

        _isDualBladeMode = !_isDualBladeMode;

        if (!_isDualBladeMode) SetGauge(0f);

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

        if (IsDualBladeMode) SetGauge(_maxGauge);
    }

    public void ResetDualBlade()
    {
        _isDualBladeMode = false;
        _hasEnteredWeaponSwitch = false;
        SetGauge(0f);

        _weaponSocketL.SetActive(false);
        _weaponSocketR.SetActive(true);
        _weaponSocketRDualBlade.SetActive(false);
        _playerAnimation.SetAnimatorControllerOfWeaponMode(false);
    }
}