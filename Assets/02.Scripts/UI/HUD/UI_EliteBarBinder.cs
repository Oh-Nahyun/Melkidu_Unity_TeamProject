using UnityEngine;

// 엘리트 한 마리를 화면 위 엘리트 바에 연결한다.
// Bind로 대상을 정하면 바가 나타나고, 체력 · 패링 누적 · 그로기를 따라가다가 처치되면 바가 불타서 사라진다.
// 엘리트를 내보내는 쪽(스포너)이 등장 때 Bind를 부른다. 씬에 미리 놓은 엘리트는 _startTarget에 넣으면 시작할 때 연결한다.
public class UI_EliteBarBinder : MonoBehaviour
{
    [SerializeField]
    private UI_EliteBar _bar;

    [Tooltip("시작할 때 바로 연결할 엘리트. 스포너가 Bind를 부르면 비워 둔다")]
    [SerializeField]
    private EliteRig _startTarget;

    [SerializeField]
    private string _displayName = "타락한 검귀";

    private EliteRig _target;
    private EliteDamageable _damageable;
    private ParryStack _parryStack;

    // EliteRig가 Awake에서 부품을 찾으므로 Start에서 연결한다
    private void Start()
    {
        if (_startTarget != null)
            Bind(_startTarget);
    }

    private void OnDisable()
    {
        Unbind();
    }

    public void Bind(EliteRig target)
    {
        Unbind();
        if (target == null || _bar == null)
            return;

        _target = target;
        _damageable = target.Damageable;
        _parryStack = target.ParryStack;

        _target.Died += HandleDied;
        if (_damageable != null)
            _damageable.Damaged += HandleDamaged;

        if (_parryStack != null)
        {
            _parryStack.StackChanged += HandleStackChanged;
            _parryStack.GroggyChanged += HandleGroggyChanged;
        }

        int threshold = _parryStack != null ? _parryStack.Threshold : 0;
        _bar.Show(_displayName, threshold);
        if (_damageable != null)
            _bar.SetHp(GetHealthRatio(), false);
    }

    public void Unbind()
    {
        if (_target == null)
            return;

        _target.Died -= HandleDied;
        if (_damageable != null)
            _damageable.Damaged -= HandleDamaged;

        if (_parryStack != null)
        {
            _parryStack.StackChanged -= HandleStackChanged;
            _parryStack.GroggyChanged -= HandleGroggyChanged;
        }

        _target = null;
        _damageable = null;
        _parryStack = null;
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        _bar.SetHp(GetHealthRatio(), true);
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

    private float GetHealthRatio()
    {
        return _damageable.MaxHealth > 0f ? _damageable.Health / _damageable.MaxHealth : 0f;
    }
}
