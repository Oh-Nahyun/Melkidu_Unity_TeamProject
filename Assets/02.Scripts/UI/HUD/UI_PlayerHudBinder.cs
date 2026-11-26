using UnityEngine;

// 플레이어 쪽 이벤트를 HUD(체력 바 · 쌍검 게이지 · 화면 테두리)에 연결한다.
// - 체력: PlayerHealth.HealthChangedEvent → 체력 바. 줄어들면 바가 흔들리고 화면 테두리가 번쩍인다
//   회색 체력(가드로 깎여 패링으로 되찾을 수 있는 체력)은 채움 뒤 회색 구간으로 보여 준다 (현재 체력 + 회색 체력까지)
//   (대시로 피할 수 없는 강공격에 맞았으면 붉은 테두리)
// - 스테미나: PlayerStamina.StaminaChangedEvent → 스테미나 바
// - 쌍검 게이지: PlayerDualBlade.GaugeChangedEvent → 한손검이면 충전량, 쌍검이면 남은 시간
//   쌍검 중에는 같은 게이지가 시간에 따라 줄어든다(가득 = 쌍검 지속 시간). 패링으로 늘고 피격으로 줄어드는 것도 그대로 보인다
//   쌍검 전환은 알리는 이벤트가 없어 상태를 매 프레임 확인한다
public class UI_PlayerHudBinder : MonoBehaviour
{
    [Header("플레이어")]
    [SerializeField]
    private PlayerHealth _playerHealth;

    [SerializeField]
    private PlayerStamina _playerStamina;

    [SerializeField]
    private PlayerDualBlade _playerDualBlade;

    [Header("HUD")]
    [SerializeField]
    private UI_ResourceBar _hpBar;

    [SerializeField]
    private UI_ResourceBar _staminaBar;

    [SerializeField]
    private UI_DualBladeGauge _gauge;

    [SerializeField]
    private UI_ScreenBorder _screenBorder;

    [Tooltip("체력 비율이 이 값 이하면 저체력 테두리를 켠다")]
    [SerializeField]
    private float _lowHpThreshold = 0.3f;

    private float _healthRatio = 1f;
    private bool _isLastHitHeavy;
    private bool _isDual;

    private void OnEnable()
    {
        if (_playerHealth != null)
        {
            _playerHealth.DamageReceivedEvent += HandleDamageReceived;
            _playerHealth.HealthChangedEvent += HandleHealthChanged;
        }

        if (_playerStamina != null)
            _playerStamina.StaminaChangedEvent += HandleStaminaChanged;

        if (_playerDualBlade != null)
            _playerDualBlade.GaugeChangedEvent += HandleGaugeChanged;
    }

    private void OnDisable()
    {
        if (_playerHealth != null)
        {
            _playerHealth.DamageReceivedEvent -= HandleDamageReceived;
            _playerHealth.HealthChangedEvent -= HandleHealthChanged;
        }

        if (_playerStamina != null)
            _playerStamina.StaminaChangedEvent -= HandleStaminaChanged;

        if (_playerDualBlade != null)
            _playerDualBlade.GaugeChangedEvent -= HandleGaugeChanged;
    }

    // 플레이어 값이 Awake에서 정해지므로, 처음 표시는 Start에서 맞춘다
    private void Start()
    {
        if (_playerHealth != null && _hpBar != null)
        {
            _healthRatio = GetRatio(_playerHealth.CurrentHealth, _playerHealth.MaxHealth);
            _hpBar.SetImmediate(_healthRatio);
            _hpBar.SetGuard(GetRatio(_playerHealth.CurrentHealth + _playerHealth.GrayHealth, _playerHealth.MaxHealth));
        }

        if (_playerStamina != null && _staminaBar != null)
            _staminaBar.SetImmediate(GetRatio(_playerStamina.CurrentStamina, _playerStamina.MaxStamina));

        if (_playerDualBlade != null && _gauge != null)
            _gauge.SetCharge(GetRatio(_playerDualBlade.Gauge, _playerDualBlade.MaxGauge));
    }

    private void Update()
    {
        if (_playerDualBlade == null || _gauge == null)
            return;

        bool isDual = _playerDualBlade.IsDualBladeMode;
        if (isDual != _isDual)
            ChangeDual(isDual);
    }

    private void ChangeDual(bool isDual)
    {
        _isDual = isDual;
        if (isDual)
        {
            _gauge.EnterDual();
            _gauge.SetDualRemaining(GetRatio(_playerDualBlade.Gauge, _playerDualBlade.MaxGauge));
        }
        else
        {
            ExitDual();
        }

        if (_screenBorder != null)
            _screenBorder.SetDual(isDual);
    }

    // 맞은 공격의 종류만 기억한다. 패링·가드로 막을 수도 있으므로 실제 체력이 줄었을 때 연출한다
    private void HandleDamageReceived(DamageInfo damageInfo)
    {
        _isLastHitHeavy = damageInfo.IgnoresDashInvincibility;
    }

    private void HandleHealthChanged(float current, float grayHealth, float max)
    {
        float ratio = GetRatio(current, max);
        bool isDamaged = ratio < _healthRatio;
        _healthRatio = ratio;

        if (_hpBar != null)
        {
            _hpBar.SetValue(ratio);
            _hpBar.SetGuard(GetRatio(current + grayHealth, max));
            if (isDamaged)
                _hpBar.PlayHitShake();
        }

        if (_screenBorder == null)
            return;

        if (isDamaged && _isLastHitHeavy)
            _screenBorder.PlayRedHit();
        else if (isDamaged)
            _screenBorder.PlayHit();

        _screenBorder.SetLowHp(ratio <= _lowHpThreshold);
    }

    private void HandleStaminaChanged(float current, float max)
    {
        if (_staminaBar != null)
            _staminaBar.SetValue(GetRatio(current, max));
    }

    // 한손검이면 충전량, 쌍검이면 남은 시간으로 보여 준다
    private void HandleGaugeChanged(float gauge, float max)
    {
        if (_gauge == null)
            return;

        if (_gauge.IsDual)
            _gauge.SetDualRemaining(GetRatio(gauge, max));
        else
            _gauge.SetCharge(GetRatio(gauge, max));
    }

    // 쌍검이 끝나면 게이지 표시는 0으로 돌아가므로, 플레이어 쪽에 남은 게이지로 다시 맞춘다
    private void ExitDual()
    {
        _gauge.ExitDual();
        _gauge.SetCharge(GetRatio(_playerDualBlade.Gauge, _playerDualBlade.MaxGauge));
    }

    private static float GetRatio(float current, float max)
    {
        return max > 0f ? current / max : 0f;
    }
}
