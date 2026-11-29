using UnityEngine;
using UnityEngine.UI;

// 화면 위 체력바
public class UI_EliteBar : MonoBehaviour
{
    private static readonly int ShowHash = Animator.StringToHash("Show");
    private static readonly int HideHash = Animator.StringToHash("Hide");
    private static readonly int GroggyHash = Animator.StringToHash("Groggy");

    [SerializeField]
    private UI_ResourceBar _hpBar;

    [SerializeField]
    private UI_GroggyPoints _groggyPoints;

    [Tooltip("체력바 오른쪽 아래 누적 데미지 숫자")]
    [SerializeField]
    private UI_DamageCounter _damageCounter;

    [Tooltip("이름. 폰트가 정해지면 TextMeshPro로 바꾼다")]
    [SerializeField]
    private Text _nameText;

    [Tooltip("보스 칭호(이름 위 작은 글자). 엘리트 바는 비워 둔다")]
    [SerializeField]
    private Text _titleText;

    [SerializeField]
    private Animator _animator;

    private bool _isShown;

    public bool IsShown => _isShown;

    // 체력 채움 색
    public Color HpColor
    {
        get => _hpBar != null ? _hpBar.FillColor : Color.white;
        set
        {
            if (_hpBar != null)
                _hpBar.FillColor = value;
        }
    }

    // 나타날 때
    public void Show(string displayName, int groggyThreshold, string title = null)
    {
        _isShown = true;
        if (_nameText != null)
            _nameText.text = displayName;

        if (_titleText != null && title != null)
            _titleText.text = title;

        if (_hpBar != null)
            _hpBar.SetImmediate(1f);

        if (_groggyPoints != null)
        {
            _groggyPoints.SetGroggy(false);
            _groggyPoints.SetStack(0, groggyThreshold);
        }

        if (_damageCounter != null)
            _damageCounter.Clear();

        if (_animator == null)
            return;

        _animator.SetBool(GroggyHash, false);
        _animator.ResetTrigger(HideHash);
        _animator.SetTrigger(ShowHash);
    }

    // 죽었을 때
    public void Hide()
    {
        _isShown = false;
        if (_animator == null)
            return;

        _animator.SetBool(GroggyHash, false);
        _animator.ResetTrigger(ShowHash);
        _animator.SetTrigger(HideHash);
    }

    // 체력(0~1)
    public void SetHp(float normalized, bool playHit)
    {
        if (_hpBar == null)
            return;

        _hpBar.SetValue(normalized);
        if (playHit)
            _hpBar.PlayHitShake();
    }

    // 실제로 깎인 체력만큼 누적 데미지에 더한다
    public void AddDamage(float amount, bool isBoosted)
    {
        if (_damageCounter != null)
            _damageCounter.Add(amount, isBoosted);
    }

    // ParryStack.StackChanged에 연결한다.
    public void SetStack(int current, int threshold)
    {
        if (_groggyPoints != null)
            _groggyPoints.SetStack(current, threshold);
    }

    // ParryStack.GroggyChanged에 연결한다.
    public void SetGroggy(bool isGroggy)
    {
        if (_groggyPoints != null)
            _groggyPoints.SetGroggy(isGroggy);

        if (_animator != null)
            _animator.SetBool(GroggyHash, isGroggy);
    }
}
