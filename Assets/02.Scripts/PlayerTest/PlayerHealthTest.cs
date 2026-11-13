using TMPro;
using UnityEngine;

// 임시 플레이어 체력 + 전투 디버그 HUD (테스트용).
// 실제 플레이어 체력/HUD 시스템이 나오면 삭제한다.
public class PlayerHealthTest : MonoBehaviour, IDamageable
{
    [SerializeField] private float _maxHealth = 200f;

    [Header("HUD (Canvas 의 TMP 텍스트)")]
    [Tooltip("플레이어 체력 표시")]
    [SerializeField] private TMP_Text _playerHealthText;

    [Tooltip("엘리트 체력 표시")]
    [SerializeField] private TMP_Text _eliteHealthText;

    [Tooltip("패링 게이지 표시")]
    [SerializeField] private TMP_Text _parryText;

    [Tooltip("자동 패링 ON/OFF 표시")]
    [SerializeField] private TMP_Text _autoParryText;

    private float _health;

    private EliteDamageable _elite;
    private ParryStack _eliteParry;
    private PlayerAttackTest _playerAttack;
    private PlayerDashTest _dash;
    private PlayerScreenFlashTest _screenFlash;

    // 마지막으로 표시한 값. 실제로 바뀔 때만 문자열을 만든다.
    private int _shownPlayerHealth = int.MinValue;
    private bool _shownPlayerDead;
    private int _shownEliteHealth = int.MinValue;
    private bool _shownEliteDead;
    private int _shownParry = int.MinValue;
    private int _shownParryThreshold = int.MinValue;
    private bool _shownGroggy;
    private int _shownAutoParry = -1;

    private bool _missingHudLogged;

    public bool IsDead => _health <= 0f;
    public float Health => _health;
    public float MaxHealth => _maxHealth;

    private void Awake()
    {
        _health = _maxHealth;
        _dash = GetComponent<PlayerDashTest>();
        _screenFlash = GetComponent<PlayerScreenFlashTest>();
    }

    private void Start()
    {
        _elite = FindFirstObjectByType<EliteDamageable>();

        if (_elite != null)
        {
            _eliteParry = _elite.GetComponent<ParryStack>();
        }

        _playerAttack = GetComponent<PlayerAttackTest>();

        WarnMissingHud();

        RefreshHud();
    }

    private void Update()
    {
        RefreshHud();
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (IsDead)
        {
            return;
        }

        // 대시 무적 중이면 피한다. 강 공격(대시 무적 불가)은 무적 중에도 맞는다.
        if (_dash != null && _dash.IsInvincible)
        {
            if (!damageInfo.IgnoresDashInvincibility)
            {
                // Debug.Log("[PlayerHealthTest] 대시 무적으로 회피");
                return;
            }

            // Debug.Log("[PlayerHealthTest] 강 공격은 대시 무적으로 피할 수 없다");
        }

        _health = Mathf.Max(0f, _health - damageInfo.Damage);

        if (_screenFlash != null)
        {
            _screenFlash.FlashHit();
        }

        // Debug.Log($"[PlayerHealthTest] 피격 -{damageInfo.Damage:0} → HP {_health:0}/{_maxHealth:0}");
    }

    private void RefreshHud()
    {
        RefreshPlayerHealth();
        RefreshEliteHealth();
        RefreshParryGauge();
        RefreshAutoParry();
    }

    private void RefreshPlayerHealth()
    {
        int health = Mathf.RoundToInt(_health);
        bool dead = IsDead;

        if (health == _shownPlayerHealth && dead == _shownPlayerDead)
        {
            return;
        }

        _shownPlayerHealth = health;
        _shownPlayerDead = dead;

        if (_playerHealthText == null)
        {
            return;
        }

        string deadMark = dead ? "  (사망)" : string.Empty;
        _playerHealthText.text = $"Player HP: {health}/{Mathf.RoundToInt(_maxHealth)}{deadMark}";
    }

    private void RefreshEliteHealth()
    {
        int health = 0;
        bool dead = false;

        if (_elite != null)
        {
            health = Mathf.RoundToInt(_elite.Health);
            dead = _elite.IsDead;
        }

        if (health == _shownEliteHealth && dead == _shownEliteDead)
        {
            return;
        }

        _shownEliteHealth = health;
        _shownEliteDead = dead;

        if (_eliteHealthText == null)
        {
            return;
        }

        if (_elite == null)
        {
            _eliteHealthText.text = "Elite HP: -";
        }
        else if (dead)
        {
            _eliteHealthText.text = "Elite HP: 사망";
        }
        else
        {
            _eliteHealthText.text = $"Elite HP: {health}/{Mathf.RoundToInt(_elite.MaxHealth)}";
        }
    }

    private void RefreshParryGauge()
    {
        int parry = 0;
        int threshold = 0;
        bool groggy = false;

        if (_eliteParry != null)
        {
            parry = _eliteParry.Current;
            threshold = _eliteParry.Threshold;
            groggy = _eliteParry.IsGroggy;
        }

        if (parry == _shownParry && threshold == _shownParryThreshold && groggy == _shownGroggy)
        {
            return;
        }

        _shownParry = parry;
        _shownParryThreshold = threshold;
        _shownGroggy = groggy;

        if (_parryText == null)
        {
            return;
        }

        if (_eliteParry == null)
        {
            _parryText.text = "패링 게이지: -";
            return;
        }

        string groggyMark = groggy ? "  (그로기)" : string.Empty;
        _parryText.text = $"패링 게이지: {parry}/{threshold}{groggyMark}";
    }

    private void RefreshAutoParry()
    {
        bool enabled = _playerAttack != null && _playerAttack.IsAutoParryEnabled;
        int state = enabled ? 1 : 0;

        if (state == _shownAutoParry)
        {
            return;
        }

        _shownAutoParry = state;

        if (_autoParryText == null)
        {
            return;
        }

        _autoParryText.text = enabled ? "자동 패링: ON" : "자동 패링: OFF";
    }

    private void WarnMissingHud()
    {
        if (_missingHudLogged)
        {
            return;
        }

        if (_playerHealthText != null && _eliteHealthText != null && _parryText != null && _autoParryText != null)
        {
            return;
        }

        _missingHudLogged = true;
        Debug.LogWarning(
            "[PlayerHealthTest] HUD TMP 참조가 비어 있습니다. Canvas 의 Player HP / Elite HP / ParingGuage / AutoParry 텍스트를 연결하세요.",
            this);
    }
}
