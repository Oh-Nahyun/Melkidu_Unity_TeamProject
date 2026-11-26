using UnityEngine;

// 보스를 화면 위 보스 바에 연결한다.
// Bind로 대상을 정하면 바가 나타나고, 체력 · 패링 누적 · 그로기를 따라가다가 처치되면 바가 불타서 사라진다.
// 1페이즈 체력이 다하면(가짜 사망) 진짜 처치와 똑같이 바가 불타서 사라진다.
// 보스가 일어나 2페이즈가 시작되면 바가 다시 나타나 차오르고, 칭호와 체력 색이 2페이즈 것으로 바뀐다.
// _battleZones(잡몹 담당 BattleZone)가 보스를 만들면 그 보스에 연결하고, 구역을 처음부터 다시 하면 바를 내린다.
// 씬에 미리 놓은 보스는 _startTarget에 넣으면 시작할 때 연결한다.
// 체력이 줄 때마다 실제로 깎인 양을 누적 데미지로 넘긴다 (2페이즈에 다시 차오르는 것은 세지 않는다).
public class UI_BossBarBinder : MonoBehaviour
{
    [SerializeField]
    private UI_EliteBar _bar;

    [Tooltip("보스를 만드는 구역들")]
    [SerializeField]
    private BattleZone[] _battleZones;

    [Tooltip("시작할 때 바로 연결할 보스. 구역이 만드는 보스는 비워 둔다")]
    [SerializeField]
    private BossHealth _startTarget;

    [SerializeField]
    private string _displayName = "검은 날개의 에레보스";

    [SerializeField]
    private string _title = "추락한 수호자";

    [Header("2페이즈")]
    [Tooltip("2페이즈에 바가 다시 나타날 때의 칭호. 비우면 1페이즈 칭호를 그대로 쓴다")]
    [SerializeField]
    private string _phase2Title = "심연에서 돌아온 자";

    [Tooltip("2페이즈 체력 채움 색")]
    [SerializeField]
    private Color _phase2HpColor = new Color(0.78f, 0.12f, 0.16f);

    private BossHealth _target;
    private ParryStack _parryStack;

    // 가짜 사망 ~ 2페이즈 시작 사이. 이때 들어오는 체력 변화는 바에 반영하지 않는다
    private bool _isFakeDead;

    // 처음 연결할 때의 체력 채움 색. 2페이즈 색에서 되돌릴 때 쓴다
    private Color _phase1HpColor;
    private bool _hasPhase1HpColor;

    private float _lastHpRatio = 1f;

    private void Start()
    {
        if (_startTarget != null)
            Bind(_startTarget);
    }

    private void OnEnable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnBossAppeared += HandleBossAppeared;
            zone.OnZoneReset += HandleZoneReset;
        }
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnBossAppeared -= HandleBossAppeared;
            zone.OnZoneReset -= HandleZoneReset;
        }

        Unbind();
    }

    public void Bind(BossHealth target)
    {
        Unbind();
        if (target == null || _bar == null)
            return;

        _target = target;
        _parryStack = target.GetComponent<ParryStack>();
        _isFakeDead = false;
        RestorePhase1Color();

        _target.HealthChanged += HandleHealthChanged;
        _target.Phase1Defeated += HandlePhase1Defeated;
        _target.Phase2Started += HandlePhase2Started;
        _target.Died += HandleDied;
        if (_parryStack != null)
        {
            _parryStack.StackChanged += HandleStackChanged;
            _parryStack.GroggyChanged += HandleGroggyChanged;
        }

        _bar.Show(_displayName, GetThreshold(), _title);
        _lastHpRatio = GetRatio(_target.CurrentHealth, _target.MaxHealth);
        _bar.SetHp(_lastHpRatio, false);
    }

    public void Unbind()
    {
        if (_target == null)
            return;

        _target.HealthChanged -= HandleHealthChanged;
        _target.Phase1Defeated -= HandlePhase1Defeated;
        _target.Phase2Started -= HandlePhase2Started;
        _target.Died -= HandleDied;
        if (_parryStack != null)
        {
            _parryStack.StackChanged -= HandleStackChanged;
            _parryStack.GroggyChanged -= HandleGroggyChanged;
        }

        _target = null;
        _parryStack = null;
        _isFakeDead = false;
    }

    private void HandleBossAppeared(GameObject boss)
    {
        Bind(boss.GetComponentInChildren<BossHealth>());
    }

    private void HandleZoneReset()
    {
        if (_target == null)
            return;

        _bar.Hide();
        Unbind();
    }

    // 줄어들 때만 바를 흔든다 (2페이즈에 다시 가득 찰 때는 흔들지 않는다)
    private void HandleHealthChanged(float current, float max)
    {
        if (_isFakeDead)
            return;

        float ratio = GetRatio(current, max);
        _bar.SetHp(ratio, ratio < _lastHpRatio);
        if (ratio < _lastHpRatio)
            _bar.AddDamage((_lastHpRatio - ratio) * max, false);

        _lastHpRatio = ratio;
    }

    private void HandleStackChanged(int current, int threshold)
    {
        _bar.SetStack(current, threshold);
    }

    private void HandleGroggyChanged(bool isGroggy)
    {
        _bar.SetGroggy(isGroggy);
    }

    // 가짜 사망: 플레이어가 이겼다고 믿도록 진짜 처치와 똑같이 바를 태운다. 연결은 끊지 않는다
    private void HandlePhase1Defeated()
    {
        _isFakeDead = true;
        _bar.Hide();
    }

    // 반전: 바가 다시 타오르며 나타나고, 칭호와 체력 색이 2페이즈 것으로 바뀐다
    private void HandlePhase2Started()
    {
        _isFakeDead = false;

        string title = string.IsNullOrEmpty(_phase2Title) ? _title : _phase2Title;
        _bar.Show(_displayName, GetThreshold(), title);

        SavePhase1Color();
        _bar.HpColor = _phase2HpColor;

        _lastHpRatio = GetRatio(_target.CurrentHealth, _target.MaxHealth);
        _bar.SetHp(_lastHpRatio, false);
    }

    private void HandleDied()
    {
        _bar.Hide();
        Unbind();
    }

    private int GetThreshold()
    {
        return _parryStack != null ? _parryStack.Threshold : 0;
    }

    private void SavePhase1Color()
    {
        if (_hasPhase1HpColor)
            return;

        _phase1HpColor = _bar.HpColor;
        _hasPhase1HpColor = true;
    }

    private void RestorePhase1Color()
    {
        if (_hasPhase1HpColor)
            _bar.HpColor = _phase1HpColor;
    }

    private static float GetRatio(float current, float max)
    {
        return max > 0f ? current / max : 0f;
    }
}
