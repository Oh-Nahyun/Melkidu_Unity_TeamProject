using UnityEngine;

// 보스를 화면 위 보스 바에 연결한다.
// Bind로 대상을 정하면 바가 나타나고, 체력 · 패링 누적 · 그로기를 따라가다가 처치되면 바가 불타서 사라진다.
// _battleZones(잡몹 담당 BattleZone)가 보스를 만들면 그 보스에 연결하고, 구역을 처음부터 다시 하면 바를 내린다.
// 씬에 미리 놓은 보스는 _startTarget에 넣으면 시작할 때 연결한다.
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

    private BossHealth _target;
    private ParryStack _parryStack;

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

        _target.HealthChanged += HandleHealthChanged;
        _target.Died += HandleDied;
        if (_parryStack != null)
        {
            _parryStack.StackChanged += HandleStackChanged;
            _parryStack.GroggyChanged += HandleGroggyChanged;
        }

        int threshold = _parryStack != null ? _parryStack.Threshold : 0;
        _bar.Show(_displayName, threshold, _title);
        _bar.SetHp(GetRatio(_target.CurrentHealth, _target.MaxHealth), false);
    }

    public void Unbind()
    {
        if (_target == null)
            return;

        _target.HealthChanged -= HandleHealthChanged;
        _target.Died -= HandleDied;
        if (_parryStack != null)
        {
            _parryStack.StackChanged -= HandleStackChanged;
            _parryStack.GroggyChanged -= HandleGroggyChanged;
        }

        _target = null;
        _parryStack = null;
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

    private void HandleHealthChanged(float current, float max)
    {
        _bar.SetHp(GetRatio(current, max), true);
    }

    private void HandleStackChanged(int current, int threshold)
    {
        _bar.SetStack(current, threshold);
    }

    private void HandleGroggyChanged(bool isGroggy)
    {
        _bar.SetGroggy(isGroggy);
    }

    private void HandleDied()
    {
        _bar.Hide();
        Unbind();
    }

    private static float GetRatio(float current, float max)
    {
        return max > 0f ? current / max : 0f;
    }
}
