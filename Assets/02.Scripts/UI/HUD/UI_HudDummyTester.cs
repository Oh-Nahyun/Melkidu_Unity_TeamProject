using UnityEngine;
using UnityEngine.InputSystem;

// Test_HUD 씬 전용 더미 입력. 실제 플레이어·엘리트·스테이지 코드가 완성되기 전까지 키보드로 HUD를 움직여 본다.
// 실제 연결 때는 이 스크립트 대신 각 담당 코드의 이벤트를 UI_ 컴포넌트의 공개 메서드에 연결한다.
public class UI_HudDummyTester : MonoBehaviour
{
    private const string HelpText =
        "HUD 테스트\n" +
        "1 : 일반 피격    2 : 붉은 공격 피격    H : 체력 회복\n" +
        "Space : 스테미나 사용(대시)\n" +
        "E : 공격 적중(게이지 충전 / 엘리트 체력)\n" +
        "Tab : 쌍검 전환(게이지 가득일 때)\n" +
        "F : 패링(엘리트 그로기 누적 / 쌍검 시간 추가)\n" +
        "R : 엘리트 등장 / 처치    B : 보스 등장 / 처치\n" +
        "N : 다음 웨이브    M : 웨이브 적 모두 처치(점이 타들어감)";

    private static readonly Rect HelpRect = new Rect(16f, 16f, 560f, 200f);

    [Header("HUD")]
    [SerializeField]
    private UI_ResourceBar _hpBar;

    [SerializeField]
    private UI_ResourceBar _staminaBar;

    [SerializeField]
    private UI_DualBladeGauge _gauge;

    [SerializeField]
    private UI_ScreenBorder _screenBorder;

    [SerializeField]
    private UI_EliteBar _eliteBar;

    [SerializeField]
    private UI_EliteBar _bossBar;

    [SerializeField]
    private UI_WaveIndicator _waveIndicator;

    [Header("플레이어 (더미 값)")]
    [SerializeField]
    private float _normalHitDamage = 0.12f;

    [SerializeField]
    private float _redHitDamage = 0.2f;

    [Tooltip("체력이 이 아래로 내려가지 않는다(테스트 편의)")]
    [SerializeField]
    private float _minHp = 0.05f;

    [Tooltip("이 비율 이하면 저체력 테두리")]
    [SerializeField]
    private float _lowHpThreshold = 0.3f;

    [SerializeField]
    private float _dashCost = 0.25f;

    [Tooltip("스테미나 회복 시작까지 기다리는 시간(초)")]
    [SerializeField]
    private float _staminaRegenDelay = 0.55f;

    [Tooltip("초당 스테미나 회복량(비율)")]
    [SerializeField]
    private float _staminaRegenRate = 0.3f;

    [Header("쌍검 게이지 (더미 값)")]
    [SerializeField]
    private float _chargePerHit = 0.12f;

    [SerializeField]
    private float _dualDuration = 15f;

    [Tooltip("쌍검 중 패링 한 번에 늘어나는 남은 시간(비율)")]
    [SerializeField]
    private float _dualParryBonus = 0.13f;

    [Header("엘리트 (더미 값)")]
    [SerializeField]
    private string _eliteDisplayName = "타락한 검귀";

    [SerializeField]
    private int _groggyThreshold = 3;

    [SerializeField]
    private float _groggyDuration = 4f;

    [SerializeField]
    private float _eliteHitDamage = 0.05f;

    [SerializeField]
    private float _eliteDualHitDamage = 0.08f;

    [Header("보스 (더미 값)")]
    [SerializeField]
    private string _bossDisplayName = "검은 날개의 에레보스";

    [SerializeField]
    private string _bossTitle = "추락한 수호자";

    [SerializeField]
    private int _bossGroggyThreshold = 5;

    [SerializeField]
    private float _bossHitDamage = 0.025f;

    [SerializeField]
    private float _bossDualHitDamage = 0.04f;

    [Header("웨이브 (더미 값)")]
    [SerializeField]
    private int _waveCount = 2;

    private float _hp = 1f;
    private float _stamina = 1f;
    private float _lastStaminaUseTime = float.NegativeInfinity;
    private float _charge;
    private float _dualRemaining;
    private readonly UI_TopBarState _elite = new UI_TopBarState();
    private readonly UI_TopBarState _boss = new UI_TopBarState();
    private int _waveIndex;

    private void Start()
    {
        if (_hpBar != null)
            _hpBar.SetImmediate(_hp);

        if (_staminaBar != null)
            _staminaBar.SetImmediate(_stamina);

        if (_gauge != null)
            _gauge.SetCharge(_charge);

        if (_waveIndicator != null)
            _waveIndicator.SetWave(_waveIndex, _waveCount);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
            HandleInput(keyboard);

        TickStamina();
        TickDual();
        TickGroggy();
    }

    private void HandleInput(Keyboard keyboard)
    {
        if (keyboard.digit1Key.wasPressedThisFrame)
            TakeDamage(_normalHitDamage, false);

        if (keyboard.digit2Key.wasPressedThisFrame)
            TakeDamage(_redHitDamage, true);

        if (keyboard.hKey.wasPressedThisFrame)
            Heal();

        if (keyboard.spaceKey.wasPressedThisFrame)
            UseStamina();

        if (keyboard.eKey.wasPressedThisFrame)
            LandAttack();

        if (keyboard.tabKey.wasPressedThisFrame)
            SwitchToDual();

        if (keyboard.fKey.wasPressedThisFrame)
            Parry();

        if (keyboard.rKey.wasPressedThisFrame)
            Toggle(_eliteBar, _elite, _eliteDisplayName, _groggyThreshold, null, _bossBar);

        if (keyboard.bKey.wasPressedThisFrame)
            Toggle(_bossBar, _boss, _bossDisplayName, _bossGroggyThreshold, _bossTitle, _eliteBar);

        if (keyboard.nKey.wasPressedThisFrame)
            NextWave();

        if (keyboard.mKey.wasPressedThisFrame && _waveIndicator != null)
            _waveIndicator.BurnDownCurrent();
    }

    private void TakeDamage(float amount, bool isRedAttack)
    {
        _hp = Mathf.Max(_minHp, _hp - amount);
        if (_hpBar != null)
        {
            _hpBar.SetValue(_hp);
            _hpBar.PlayHitShake();
        }

        if (_screenBorder == null)
            return;

        if (isRedAttack)
            _screenBorder.PlayRedHit();
        else
            _screenBorder.PlayHit();

        _screenBorder.SetLowHp(_hp <= _lowHpThreshold);
    }

    private void Heal()
    {
        _hp = 1f;
        if (_hpBar != null)
            _hpBar.SetValue(_hp);

        if (_screenBorder != null)
            _screenBorder.SetLowHp(false);
    }

    private void UseStamina()
    {
        bool isBroken = _stamina < _dashCost;
        _stamina = Mathf.Max(0f, _stamina - _dashCost);
        _lastStaminaUseTime = Time.time;
        if (_staminaBar == null)
            return;

        _staminaBar.SetValue(_stamina);
        if (isBroken)
            _staminaBar.PlayHitShake();
    }

    private void TickStamina()
    {
        if (_stamina >= 1f || Time.time - _lastStaminaUseTime < _staminaRegenDelay)
            return;

        _stamina = Mathf.Min(1f, _stamina + _staminaRegenRate * Time.deltaTime);
        if (_staminaBar != null)
            _staminaBar.SetValue(_stamina);
    }

    private void LandAttack()
    {
        bool isDual = _gauge != null && _gauge.IsDual;
        if (!isDual)
        {
            _charge = Mathf.Min(1f, _charge + _chargePerHit);
            if (_gauge != null)
                _gauge.SetCharge(_charge);
        }

        HitBar(_eliteBar, _elite, isDual ? _eliteDualHitDamage : _eliteHitDamage);
        HitBar(_bossBar, _boss, isDual ? _bossDualHitDamage : _bossHitDamage);
    }

    private static void HitBar(UI_EliteBar bar, UI_TopBarState state, float damage)
    {
        if (bar == null || !bar.IsShown)
            return;

        state.Hp = Mathf.Max(0f, state.Hp - damage);
        bar.SetHp(state.Hp, true);
        if (state.Hp <= 0f)
            bar.Hide();
    }

    private void SwitchToDual()
    {
        if (_gauge == null || _gauge.IsDual || _charge < 1f)
            return;

        _dualRemaining = 1f;
        _gauge.EnterDual();
        if (_screenBorder != null)
            _screenBorder.SetDual(true);
    }

    private void TickDual()
    {
        if (_gauge == null || !_gauge.IsDual)
            return;

        _dualRemaining -= Time.deltaTime / _dualDuration;
        if (_dualRemaining > 0f)
        {
            _gauge.SetDualRemaining(_dualRemaining);
            return;
        }

        _charge = 0f;
        _gauge.ExitDual();
        if (_screenBorder != null)
            _screenBorder.SetDual(false);
    }

    private void Parry()
    {
        if (_gauge != null && _gauge.IsDual)
        {
            _dualRemaining = Mathf.Min(1f, _dualRemaining + _dualParryBonus);
            _gauge.SetDualRemaining(_dualRemaining);
        }

        ParryBar(_eliteBar, _elite, _groggyThreshold);
        ParryBar(_bossBar, _boss, _bossGroggyThreshold);
    }

    // ParryStack.Add()와 같은 순서로 이벤트를 흉내 낸다: 누적 → (가득 차면) 0으로 초기화 → 그로기
    private void ParryBar(UI_EliteBar bar, UI_TopBarState state, int threshold)
    {
        if (bar == null || !bar.IsShown || state.IsGroggy)
            return;

        state.Stack++;
        bar.SetStack(state.Stack, threshold);
        if (state.Stack < threshold)
            return;

        state.Stack = 0;
        bar.SetStack(state.Stack, threshold);
        state.IsGroggy = true;
        state.GroggyEndTime = Time.time + _groggyDuration;
        bar.SetGroggy(true);
    }

    private void TickGroggy()
    {
        TickGroggy(_eliteBar, _elite);
        TickGroggy(_bossBar, _boss);
    }

    private static void TickGroggy(UI_EliteBar bar, UI_TopBarState state)
    {
        if (!state.IsGroggy || Time.time < state.GroggyEndTime)
            return;

        state.IsGroggy = false;
        if (bar != null)
            bar.SetGroggy(false);
    }

    // 엘리트와 보스 바는 같은 자리에 뜨므로, 하나를 띄우면 다른 하나는 내린다
    private static void Toggle(UI_EliteBar bar, UI_TopBarState state, string displayName, int threshold, string title, UI_EliteBar other)
    {
        if (bar == null)
            return;

        if (bar.IsShown)
        {
            bar.Hide();
            return;
        }

        if (other != null && other.IsShown)
            other.Hide();

        state.Reset();
        bar.Show(displayName, threshold, title);
    }

    private void NextWave()
    {
        if (_waveIndicator == null || _waveCount <= 0)
            return;

        _waveIndex = (_waveIndex + 1) % _waveCount;
        _waveIndicator.SetWave(_waveIndex, _waveCount);
    }

    private void OnGUI()
    {
        GUI.Label(HelpRect, HelpText);
    }

    // 화면 위 체력바 하나의 더미 상태(엘리트·보스 각각)
    private sealed class UI_TopBarState
    {
        public float Hp = 1f;
        public int Stack;
        public bool IsGroggy;
        public float GroggyEndTime = float.NegativeInfinity;

        public void Reset()
        {
            Hp = 1f;
            Stack = 0;
            IsGroggy = false;
            GroggyEndTime = float.NegativeInfinity;
        }
    }
}
